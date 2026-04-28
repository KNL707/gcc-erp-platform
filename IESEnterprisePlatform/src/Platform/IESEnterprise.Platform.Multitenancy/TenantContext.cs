using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Scoped implementation of ITenantContext.
/// Populated by TenantResolutionMiddleware at the start of each request.
/// Registered as Scoped — one instance per HTTP request.
///
/// Background consumers (MassTransit) must NOT use this class.
/// They resolve TenantSlug from DomainEventEnvelope directly.
/// </summary>
public sealed class TenantContext : ITenantContext
{
    private TenantId? _tenantId;
    private string? _tenantSlug;

    /// <inheritdoc />
    public TenantId CurrentTenantId =>
        _tenantId ?? throw new InvalidOperationException(
            "Tenant has not been resolved for this request. " +
            "Ensure TenantResolutionMiddleware is registered before any " +
            "middleware or endpoint that accesses ITenantContext.");

    /// <inheritdoc />
    public string CurrentTenantSlug =>
        _tenantSlug ?? throw new InvalidOperationException(
            "Tenant has not been resolved for this request. " +
            "Ensure TenantResolutionMiddleware is registered before any " +
            "middleware or endpoint that accesses ITenantContext.");

    /// <inheritdoc />
    public bool IsResolved => _tenantId is not null && _tenantSlug is not null;

    /// <summary>
    /// Sets the resolved tenant identity. Called only by TenantResolutionMiddleware.
    /// Must not be called from application or domain code.
    /// </summary>
    /// <param name="tenantId">The resolved TenantId.</param>
    /// <param name="tenantSlug">The resolved slug (e.g. "acme").</param>
    internal void Resolve(TenantId tenantId, string tenantSlug)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantSlug);

        _tenantId   = tenantId;
        _tenantSlug = tenantSlug.ToLowerInvariant().Trim();
    }
}
