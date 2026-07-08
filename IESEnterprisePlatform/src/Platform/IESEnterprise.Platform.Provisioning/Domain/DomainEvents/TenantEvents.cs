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

// ── ProvisioningStatus workflow events (Session 2) ─────────────────────────

/// <summary>
/// Raised when a Draft Tenant is submitted for approval (Draft -> PendingApproval).
/// </summary>
public sealed record TenantSubmittedForApproval(
    TenantId TenantId,
    string TenantSlug,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when a PendingApproval Tenant is approved (PendingApproval -> Approved).
/// </summary>
public sealed record TenantApproved(
    TenantId TenantId,
    string TenantSlug,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when a PendingApproval Tenant is rejected (PendingApproval -> Rejected).
/// Terminal — consumed by notification/ops tooling to alert the requester.
/// </summary>
public sealed record TenantRejected(
    TenantId TenantId,
    string TenantSlug,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when infrastructure provisioning begins for an Approved Tenant
/// (Approved -> Provisioning).
/// </summary>
public sealed record TenantProvisioningStarted(
    TenantId TenantId,
    string TenantSlug,
    DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record TenantDeprovisioned(
    TenantId TenantId, string TenantSlug, string CompanyName, string OwnerEmail,
    string Reason, DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when a Provisioning Tenant becomes fully Active (Provisioning -> Active).
/// Distinct from the legacy TenantProvisioned event raised by CompleteProvisioning().
/// </summary>
public sealed record TenantActivated(
    TenantId TenantId,
    string TenantSlug,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record TenantMarkedReadOnly(
    TenantId TenantId,
    string TenantSlug,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record TenantReadOnlyCleared(
    TenantId TenantId,
    string TenantSlug,
    DateTimeOffset OccurredAt) : IDomainEvent;