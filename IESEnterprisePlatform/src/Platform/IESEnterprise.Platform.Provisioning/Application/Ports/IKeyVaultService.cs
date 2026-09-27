namespace IESEnterprise.Platform.Provisioning.Application.Ports;

public interface IKeyVaultService
{
    Task<string?> GetSecretAsync(string key, CancellationToken ct = default);
    Task SetSecretAsync(string key, string value, CancellationToken ct = default);

    // Added for WhatsApp multi-number-per-tenant support — see
    // WhatsAppServerSide.SPEC.md. Both additive; no existing signature changed.

    /// <summary>
    /// Deletes a secret by key. No-op (does not throw) if the key doesn't
    /// exist — matches SetSecretAsync's existing idempotent-upsert philosophy.
    /// </summary>
    Task DeleteSecretAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Lists every key currently stored that starts with the given prefix.
    /// Used where a caller needs to enumerate a tenant's own keys (e.g.
    /// "every WhatsApp number configured for tenant X") — NOT intended as
    /// a general search facility; callers should scope prefixes narrowly
    /// to data they already have a right to see.
    /// </summary>
    Task<IReadOnlyList<string>> ListKeysByPrefixAsync(string prefix, CancellationToken ct = default);
}