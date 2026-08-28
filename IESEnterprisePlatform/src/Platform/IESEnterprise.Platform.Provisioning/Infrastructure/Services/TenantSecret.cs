namespace IESEnterprise.Platform.Provisioning.Infrastructure.Services;

/// <summary>
/// EF-mapped storage entity for platform.TenantSecrets. Deliberately NOT a
/// domain aggregate — this is pure infrastructure state (durable replacement
/// for NullKeyVaultService's in-memory dictionary), not a bounded-context
/// concept with its own invariants/lifecycle. Lives in Infrastructure, not
/// Domain, on purpose.
/// </summary>
public sealed class TenantSecret
{
    public string SecretKey { get; set; } = null!;      // "connstr--{slug}--{context}"
    public byte[] EncryptedValue { get; set; } = null!;  // AES-GCM ciphertext
    public byte[] Nonce { get; set; } = null!;           // AES-GCM nonce, 12 bytes
    public byte[] Tag { get; set; } = null!;             // AES-GCM auth tag, 16 bytes
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}