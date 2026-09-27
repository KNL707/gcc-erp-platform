using System.Collections.Concurrent;
using IESEnterprise.Platform.Provisioning.Application.Ports;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Services;

/// <summary>
/// In-memory, non-durable IKeyVaultService — retained for unit tests that
/// don't want real SQL Server access (per P1.5 session notes). NOT the DI
/// default anymore — see ProvisioningExtensions.cs, which registers
/// SqlServerKeyVaultService instead.
///
/// Updated this session: added DeleteSecretAsync/ListKeysByPrefixAsync to
/// match IKeyVaultService's new shape (WhatsApp multi-number-per-tenant
/// support — see WhatsAppServerSide.SPEC.md). Same drift risk noted in this
/// class's own history applies here too — if IKeyVaultService changes again,
/// this class needs to change with it or it's a straight CS0535 next time.
/// </summary>
public sealed class NullKeyVaultService : IKeyVaultService
{
    private readonly ConcurrentDictionary<string, string> _secrets = new();

    public Task<string?> GetSecretAsync(string key, CancellationToken ct = default)
    {
        _secrets.TryGetValue(key, out var value);
        return Task.FromResult(value);
    }

    public Task SetSecretAsync(string key, string value, CancellationToken ct = default)
    {
        _secrets[key] = value;
        return Task.CompletedTask;
    }

    public Task DeleteSecretAsync(string key, CancellationToken ct = default)
    {
        _secrets.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListKeysByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        IReadOnlyList<string> matches = _secrets.Keys
            .Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
            .ToList();
        return Task.FromResult(matches);
    }
}