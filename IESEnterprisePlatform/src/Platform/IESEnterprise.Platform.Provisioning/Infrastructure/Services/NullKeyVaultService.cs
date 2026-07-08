using System.Collections.Concurrent;
using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Services;

public sealed class NullKeyVaultService : IKeyVaultService
{
    private readonly ConcurrentDictionary<Guid, string> _secrets = new();

    public Task<SecretRef> StoreSecretAsync(
        TenantId tenantId, string plaintextValue, CancellationToken ct = default)
    {
        var refId = Guid.NewGuid();
        _secrets[refId] = plaintextValue;
        return Task.FromResult(new SecretRef(refId.ToString()));
    }

    public Task<string> ResolveSecretAsync(SecretRef secretRef, CancellationToken ct = default)
    {
        if (!Guid.TryParse(secretRef.Value, out var refId) || !_secrets.TryGetValue(refId, out var value))
            throw new KeyNotFoundException($"No secret registered for ref '{secretRef.Value}'.");

        return Task.FromResult(value);
    }
}