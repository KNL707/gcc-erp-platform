using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CustomerRelationship.Domain.DomainEvents;

public sealed record AccountCreated(
    Guid AccountId,
    Guid TenantId,
    string Name,
    string AccountType,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record AccountUpdated(
    Guid AccountId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ContactCreated(
    Guid ContactId,
    Guid AccountId,
    Guid TenantId,
    string FullName,
    string Email,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ContactTagged(
    Guid ContactId,
    Guid TenantId,
    string Tag,
    DateTimeOffset OccurredAt) : IDomainEvent;

// Session 1 — expanded with optional contact fields at end
public sealed record LeadCreated(
    Guid LeadId,
    Guid TenantId,
    Guid? AccountId,
    string Description,
    string Source,
    DateTimeOffset OccurredAt,
    // new optional contact fields — positional defaults keep existing callers compiling:
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Company = null) : IDomainEvent, ITenantScopedMessage;

/// <summary>
/// Published when a Lead is qualified and ready to become an Opportunity.
/// Consumed by SalesManagement context to create an Opportunity.
/// Cross-context boundary — published via MassTransit Outbox.
/// </summary>
public sealed record LeadQualified(
    Guid LeadId,
    Guid TenantId,
    Guid AccountId,
    Guid? ContactId,
    string Description,
    string Source,
    Guid QualifiedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record LeadDisqualified(
    Guid LeadId,
    Guid TenantId,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

/// <summary>
/// Published when a Qualified Lead is converted to an Opportunity.
/// Consumed by SalesManagement context to establish SalesRepresentative assignment.
/// Cross-context boundary — published via MassTransit Outbox.
/// </summary>
public sealed record LeadConverted(Guid LeadId, Guid OpportunityId, Guid TenantId, Guid AccountId,
    Guid? ContactId,string Title, Guid BusinessUnitId, DateTimeOffset OccurredAt,
    decimal? EstimatedValue = null, int? ReadinessScore = null,
    string? PurchaseLikelihood = null) : IDomainEvent, ITenantScopedMessage;



// Session 2 — expanded with optional value fields at end
public sealed record OpportunityCreated(
    Guid OpportunityId,
    Guid TenantId,
    Guid LeadId,
    Guid AccountId,
    Guid? ContactId,
    string Title,
    Guid BusinessUnitId,
    DateTimeOffset OccurredAt,
    // new optional value fields — positional defaults keep existing callers compiling:
    decimal? EstimatedValue = null,
    string? Currency = null) : IDomainEvent;

public sealed record OpportunityStageAdvanced(
    Guid OpportunityId,
    Guid TenantId,
    Guid AccountId,
    string PreviousStatus,
    string NewStatus,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record OpportunityWon(
    Guid OpportunityId,
    Guid TenantId,
    Guid AccountId,
    Guid LeadId,
    Guid? ContactId,
    string CloseReason,
    string? CloseNotes,
    Guid? ClosedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record OpportunityLost(
    Guid OpportunityId,
    Guid TenantId,
    Guid AccountId,
    Guid LeadId,
    Guid? ContactId,
    string CloseReason,
    string? CloseNotes,
    Guid? ClosedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when an Account is deactivated.
/// Consumed by SalesManagement to suspend any active pipeline entries
/// associated with this account, and by the UI to reflect inactive state.
/// </summary>
public sealed record AccountDeactivated(
    Guid AccountId,
    Guid TenantId,
    string AccountName,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when an Account's type is promoted to Customer.
/// Consumed by SalesManagement as a signal that the Prospect-to-Customer
/// conversion has occurred at the CRM level — distinct from OpportunityWon,
/// which is a Sales event. Both may fire for the same business transaction.
/// </summary>
public sealed record AccountConvertedToCustomer(
    Guid AccountId,
    Guid TenantId,
    string AccountName,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when an Account's contact information (email or phone) is updated.
/// Deliberate decision: raising this event because contact info changes are
/// relevant to downstream notification and communication services.
/// Kept separate from AccountUpdated (which covers name/industry/billing)
/// to allow consumers to subscribe selectively.
/// </summary>
public sealed record AccountContactInfoUpdated(
    Guid AccountId,
    Guid TenantId,
    string? Email,
    string? Phone,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── Session 1 (Opportunity Stage Attachments plan) ─────────────────────────
// Raised by OpportunityStageAttachment.Create(). No cross-context consumer
// exists yet — these stay CRM-internal (e.g. for an in-app activity feed)
// unless a future session wires a MassTransit consumer for notifications.

/// <summary>
/// Raised when a document is uploaded and attached to an Opportunity at a
/// specific pipeline stage.
/// </summary>
public sealed record OpportunityStageAttachmentUploaded(
    Guid AttachmentId,
    Guid TenantId,
    Guid OpportunityId,
    Guid BusinessUnitId,
    string Stage,
    string FileName,
    long FileSizeBytes,
    Guid UploadedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when a previously uploaded attachment is soft-deleted.
/// </summary>
public sealed record OpportunityStageAttachmentDeleted(
    Guid AttachmentId,
    Guid TenantId,
    Guid OpportunityId,
    Guid DeletedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record OpportunityStatusChanged(
    Guid HistoryId,
    Guid TenantId,
    Guid OpportunityId,
    Guid BusinessUnitId,
    string FromStage,
    string ToStage,
    string? Reason,
    string? Notes,
    Guid? ChangedByUserId,
    string? ChangedByUserName,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record OpportunityAssigned(
    Guid OpportunityId,
    Guid TenantId,
    Guid BusinessUnitId,
    Guid? PreviousUserId,
    Guid AssignedToUserId,
    string AssignedToUserName,
    Guid AssignedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;