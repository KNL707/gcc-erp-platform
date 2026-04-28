using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Provides the identity of the current Tenant for the duration of a request.
///
/// Populated by TenantResolutionMiddleware from the subdomain slug in the
/// incoming HTTP request. Available throughout the request pipeline via DI.
///
/// Rules:
/// - Never cache ITenantContext beyond the current request scope
/// - Background consumers (MassTransit) must NOT use ITenantContext —
///   they resolve TenantSlug from the DomainEventEnvelope instead
/// - ITenantContext is registered as Scoped — one instance per HTTP request
/// </summary>
public interface ITenantContext
{
    /// <summary>
    /// The unique identifier of the current Tenant.
    /// Throws InvalidOperationException if accessed before tenant resolution.
    /// </summary>
    TenantId CurrentTenantId { get; }

    /// <summary>
    /// The URL-safe slug of the current Tenant (e.g. "acme", "beta-group").
    /// Used by ITenantConnectionResolver and ITenantSchemaResolver.
    /// </summary>
    string CurrentTenantSlug { get; }

    /// <summary>
    /// Returns true when a tenant has been successfully resolved for this request.
    /// Always check this before accessing CurrentTenantId in middleware.
    /// </summary>
    bool IsResolved { get; }
}
