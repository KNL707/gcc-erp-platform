using System.Collections.Concurrent;
using IESEnterprise.Platform.Provisioning.Application.Ports;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Services;

/// <summary>
/// In-memory, non-durable IKeyVaultService — retained for unit tests that
/// don't want real SQL Server access (per P1.5 session notes). NOT the DI
/// default anymore — see ProvisioningExtensions.cs, which registers
/// SqlServerKeyVaultService instead.
///
/// Fixed this session: this class had drifted out of sync with
/// IKeyVaultService's current shape (GetSecretAsync/SetSecretAsync by plain
/// string key), still implementing an older StoreSecretAsync/ResolveSecretAsync
/// contract keyed by SecretRef/TenantId that no longer exists on the
/// interface — a straight compile error (CS0535), not a design change.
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
}