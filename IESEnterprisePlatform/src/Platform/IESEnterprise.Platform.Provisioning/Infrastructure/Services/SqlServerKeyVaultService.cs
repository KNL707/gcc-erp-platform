using System.Security.Cryptography;
using System.Text;
using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Services;

/// <summary>
/// Durable replacement for NullKeyVaultService. Stores secrets in
/// platform.TenantSecrets, encrypted with AES-256-GCM. Uses the SAME
/// "Platform" connection string as PlatformDbContext everywhere else —
/// deliberately not a separately-configured connection, to avoid a
/// circular "secret store needs its own secret" problem.
///
/// Scoped lifetime — matches PlatformDbContext. If any OTHER injection
/// site assumed IKeyVaultService was Singleton, that assumption needs
/// re-checking before this ships (see P1.5 session notes).
///
/// Updated this session: added DeleteSecretAsync/ListKeysByPrefixAsync
/// (WhatsApp multi-number-per-tenant support — see
/// WhatsAppServerSide.SPEC.md). ListKeysByPrefixAsync relies on
/// TenantSecrets.SecretKey having no TenantId column and being a plain,
/// prefix-queryable string PK — confirmed via TenantSecretConfiguration.cs.
/// CAVEAT: EF Core's .StartsWith() -> SQL Server LIKE translation does not
/// escape '%'/'_' embedded in the prefix parameter itself. Not a practical
/// risk given callers only ever pass rigidly-structured prefixes like
/// "whatsapp--{tenantSlug}--", but noted rather than silently assumed safe.
/// </summary>
public sealed class SqlServerKeyVaultService(
    PlatformDbContext db,
    IConfiguration configuration) : IKeyVaultService
{
    // ASSUMED config key — confirm naming convention with the rest of
    // appsettings.json before finalizing. Must be a 32-byte (256-bit) key,
    // base64-encoded in config, e.g. via `openssl rand -base64 32`.
    private readonly Lazy<byte[]> _encryptionKey = new(() =>
    {
        var base64Key = configuration["TenantSecrets:EncryptionKey"]
            ?? throw new InvalidOperationException(
                "Configuration key 'TenantSecrets:EncryptionKey' is required " +
                "for SqlServerKeyVaultService — generate one with " +
                "`openssl rand -base64 32` and store it outside source control " +
                "(User Secrets in dev, real secret management in prod — " +
                "this key itself cannot live in appsettings.json checked into git).");

        var key = Convert.FromBase64String(base64Key);
        if (key.Length != 32)
            throw new InvalidOperationException(
                $"TenantSecrets:EncryptionKey must decode to exactly 32 bytes " +
                $"(256-bit AES key) — got {key.Length}.");
        return key;
    });

    public async Task<string?> GetSecretAsync(string key, CancellationToken ct = default)
    {
        var record = await db.TenantSecrets
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.SecretKey == key, ct);

        if (record is null)
            return null;

        return Decrypt(record.EncryptedValue, record.Nonce, record.Tag);
    }

    public async Task SetSecretAsync(string key, string value, CancellationToken ct = default)
    {
        var (ciphertext, nonce, tag) = Encrypt(value);
        var now = DateTimeOffset.UtcNow;

        // Idempotent upsert — P3/P4's redelivery-safe secret-writing loop
        // will call this repeatedly; must not throw or duplicate on a
        // second call with the same key.
        var existing = await db.TenantSecrets
            .FirstOrDefaultAsync(x => x.SecretKey == key, ct);

        if (existing is null)
        {
            db.TenantSecrets.Add(new TenantSecret
            {
                SecretKey = key,
                EncryptedValue = ciphertext,
                Nonce = nonce,
                Tag = tag,
                CreatedAt = now,
                UpdatedAt = now
            });
        }
        else
        {
            existing.EncryptedValue = ciphertext;
            existing.Nonce = nonce;
            existing.Tag = tag;
            existing.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct); // rule 5.8-adjacent — save, not just stage
    }

    public async Task DeleteSecretAsync(string key, CancellationToken ct = default)
    {
        var existing = await db.TenantSecrets
            .FirstOrDefaultAsync(x => x.SecretKey == key, ct);

        if (existing is null)
            return; // no-op — matches SetSecretAsync's idempotent philosophy

        db.TenantSecrets.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<string>> ListKeysByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        return await db.TenantSecrets
            .AsNoTracking()
            .Where(x => x.SecretKey.StartsWith(prefix))
            .Select(x => x.SecretKey)
            .ToListAsync(ct);
    }

    private (byte[] Ciphertext, byte[] Nonce, byte[] Tag) Encrypt(string plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(12); // AES-GCM standard nonce size
        var tag = new byte[16];
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];

        using var aesGcm = new AesGcm(_encryptionKey.Value, tagSizeInBytes: 16);
        aesGcm.Encrypt(nonce, plaintextBytes, ciphertext, tag);

        return (ciphertext, nonce, tag);
    }

    private string Decrypt(byte[] ciphertext, byte[] nonce, byte[] tag)
    {
        var plaintextBytes = new byte[ciphertext.Length];

        using var aesGcm = new AesGcm(_encryptionKey.Value, tagSizeInBytes: 16);
        aesGcm.Decrypt(nonce, ciphertext, tag, plaintextBytes);

        return Encoding.UTF8.GetString(plaintextBytes);
    }
}