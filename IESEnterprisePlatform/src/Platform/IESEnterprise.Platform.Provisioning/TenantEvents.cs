using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Domain.DomainEvents;

/// <summary>
/// Raised when a new Tenant has been successfully provisioned.
/// Consumed by all bounded contexts to initialise tenant-specific
/// reference data and default configuration.
/// </summary>
public sealed record TenantProvisioned(
    TenantId TenantId,
    string TenantSlug,
    string CompanyName,
    string TemplateCode,
    string OwnerEmail,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when a Tenant is suspended (e.g. non-payment, compliance breach).
/// Consumed by SecurityAndAccess to revoke all active sessions.
/// </summary>
public sealed record TenantSuspended(
    TenantId TenantId,
    string TenantSlug,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when a suspended Tenant is reactivated.
/// </summary>
public sealed record TenantReactivated(
    TenantId TenantId,
    string TenantSlug,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when a Tenant's licensed modules or configuration changes.
/// </summary>
public sealed record TenantConfigurationUpdated(
    TenantId TenantId,
    string TenantSlug,
    IReadOnlyList<string> EnabledModules,
    DateTimeOffset OccurredAt) : IDomainEvent;
