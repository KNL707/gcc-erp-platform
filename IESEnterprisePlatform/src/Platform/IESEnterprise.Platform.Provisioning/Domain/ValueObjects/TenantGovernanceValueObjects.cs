using System.Text.RegularExpressions;

namespace IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

/// <summary>
/// A verified custom domain mapped to a Tenant (e.g. "app.acmecorp.com").
/// This VO only enforces basic hostname shape at construction time.
/// Actual DNS readiness (CNAME resolution) is verified separately via a
/// dedicated DNS check — see the "Verify DNS" endpoint added in Session 4.
/// </summary>
public sealed record CustomDomain
{
    public string Value { get; }

    public CustomDomain(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Custom domain cannot be empty.", nameof(value));

        var trimmed = value.Trim().ToLowerInvariant();

        if (trimmed.Length > 253)
            throw new ArgumentException(
                "Custom domain exceeds maximum hostname length (253).", nameof(value));

        if (!Regex.IsMatch(
                trimmed,
                @"^(?=.{1,253}$)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,}$"))
            throw new ArgumentException($"'{value}' is not a valid domain name.", nameof(value));

        Value = trimmed;
    }
}

/// <summary>
/// The Azure region a Tenant's dedicated infrastructure is (or will be) hosted in.
///
/// Phase 1 (Session 4) scope: capture + Chart-of-Accounts template selection only.
/// Actual regional routing of ITenantConnectionResolver is explicitly deferred —
/// IRegionalConnectionStringProvider (Session 4) returns the single existing
/// connection string regardless of this value until true multi-region support
/// is built (Phase 2/3, not in the current 8-session plan).
/// </summary>
public enum HostingRegion
{
    UaeCentral = 1,
    EuWest = 2,
    UsEast = 3
}

/// <summary>
/// Soft governance limits for a Tenant. All limits are optional (null = unlimited).
///
/// Enforcement (Session 6):
/// - MaxUsers: soft-warn — user is still created, UI surfaces a dismissible warning
/// - StorageLimitGB: soft-warn — same treatment on storage-consuming actions
/// - ApiRateLimitPerMinute: hard-block — genuine HTTP 429 via rate-limiting middleware
/// </summary>
public sealed record TenantQuotas
{
    public int? MaxUsers { get; }
    public int? ApiRateLimitPerMinute { get; }
    public int? StorageLimitGB { get; }

    public static readonly TenantQuotas Unlimited = new(null, null, null);

    public TenantQuotas(int? maxUsers, int? apiRateLimitPerMinute, int? storageLimitGB)
    {
        if (maxUsers is < 0)
            throw new ArgumentOutOfRangeException(nameof(maxUsers), "MaxUsers cannot be negative.");
        if (apiRateLimitPerMinute is < 0)
            throw new ArgumentOutOfRangeException(nameof(apiRateLimitPerMinute), "ApiRateLimitPerMinute cannot be negative.");
        if (storageLimitGB is < 0)
            throw new ArgumentOutOfRangeException(nameof(storageLimitGB), "StorageLimitGB cannot be negative.");

        MaxUsers = maxUsers;
        ApiRateLimitPerMinute = apiRateLimitPerMinute;
        StorageLimitGB = storageLimitGB;
    }
}

/// <summary>
/// An opaque reference to a secret held in an external secret store
/// (e.g. an Azure Key Vault secret name/URI). The raw secret value is NEVER
/// stored on the Tenant aggregate or in the platform database — only this
/// reference. Resolution against a real secret store is deferred indefinitely
/// (Session 8 decision) — IKeyVaultService ships as a NullKeyVaultService stub.
/// </summary>
public sealed record SecretRef
{
    public string Value { get; }

    public SecretRef(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Secret reference cannot be empty.", nameof(value));

        Value = value.Trim();
    }
}

/// <summary>
/// Identity provider protocol for tenant-level SSO.
/// OIDC only in Phase 1 (Session 5 decision) — SAML is reserved but rejected
/// by ExternalIdentityProvider's constructor until/unless a future decision
/// adds a new locked package dependency for SAML support.
/// </summary>
public enum ExternalIdentityProviderType
{
    Oidc = 1,

    /// <summary>Reserved for future use. Not implemented — constructor rejects this value.</summary>
    Saml = 2
}

/// <summary>
/// OIDC identity provider configuration for tenant-level SSO.
/// See Session 5: TenantResolutionMiddleware challenges this provider when
/// configured, falls back to local SHA256 login when null.
/// </summary>
public sealed record ExternalIdentityProvider
{
    public ExternalIdentityProviderType ProviderType { get; }
    public string MetadataUrl { get; }
    public string ClientId { get; }
    public SecretRef ClientSecretRef { get; }

    public ExternalIdentityProvider(
        ExternalIdentityProviderType providerType,
        string metadataUrl,
        string clientId,
        SecretRef clientSecretRef)
    {
        if (providerType != ExternalIdentityProviderType.Oidc)
            throw new ArgumentException(
                "Only OIDC is supported in Phase 1. SAML is not yet implemented.",
                nameof(providerType));

        if (string.IsNullOrWhiteSpace(metadataUrl) || !Uri.TryCreate(metadataUrl, UriKind.Absolute, out _))
            throw new ArgumentException($"'{metadataUrl}' is not a valid absolute URL.", nameof(metadataUrl));

        if (string.IsNullOrWhiteSpace(clientId))
            throw new ArgumentException("ClientId is required.", nameof(clientId));

        ProviderType = providerType;
        MetadataUrl = metadataUrl.Trim();
        ClientId = clientId.Trim();
        ClientSecretRef = clientSecretRef ?? throw new ArgumentNullException(nameof(clientSecretRef));
    }
}

/// <summary>
/// Billing/cost-allocation metadata for a Tenant. Informational only in Phase 1 —
/// no billing enforcement logic reads these fields yet.
/// </summary>
public sealed record BillingInfo
{
    public string? CostCenter { get; }
    public string? BillingId { get; }

    public static readonly BillingInfo Empty = new(null, null);

    public BillingInfo(string? costCenter, string? billingId)
    {
        CostCenter = string.IsNullOrWhiteSpace(costCenter) ? null : costCenter.Trim();
        BillingId = string.IsNullOrWhiteSpace(billingId) ? null : billingId.Trim();
    }
}