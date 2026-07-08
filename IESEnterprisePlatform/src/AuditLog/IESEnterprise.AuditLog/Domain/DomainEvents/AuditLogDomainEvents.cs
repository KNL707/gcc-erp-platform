using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.AuditLog.Domain.ValueObjects;

namespace IESEnterprise.AuditLog.Domain.DomainEvents;

/// <summary>Raised when an AuditEntry is recorded. Internal to this context in Phase 1 —
/// nothing currently consumes it cross-context, but it exists for symmetry with every
/// other aggregate and to leave room for a future "live audit feed" consumer.</summary>
public sealed record AuditEntryRecorded(
    AuditEntryId AuditEntryId, TenantId TenantId, string SourceContext,
    string Action, string EntityType, string EntityId,
    DateTimeOffset OccurredAt) : IDomainEvent;