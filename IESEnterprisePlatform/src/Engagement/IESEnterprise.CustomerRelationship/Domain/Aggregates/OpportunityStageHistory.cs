using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>
/// Strongly-typed ID for OpportunityStageHistory. Plain record, no interface (rule 5.7).
/// </summary>
public sealed record OpportunityStageHistoryId(Guid Value)
{
    public static OpportunityStageHistoryId New() => new(Guid.NewGuid());
}

/// <summary>
/// Append-only audit trail entry for an Opportunity's stage transitions.
///
/// UBIQUITOUS_LANGUAGE: "Stage History" / "Timeline Entry".
///
/// Own aggregate root, own repository — same rationale as OpportunityStageAttachment:
/// keeps the Opportunity aggregate itself free of audit-log concerns. Written
/// directly by AdvanceOpportunityStageHandler / MarkOpportunityWonHandler /
/// MarkOpportunityLostHandler alongside the existing OpportunityStageAdvanced /
/// OpportunityWon / OpportunityLost domain events — this table is a queryable
/// read-model, not a replacement for those events.
///
/// Immutable once created — no update or delete methods. A history row is a
/// permanent fact about what happened.
/// </summary>
public sealed class OpportunityStageHistory : AggregateRoot<OpportunityStageHistoryId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public OpportunityId OpportunityId { get; private set; } = null!;
    public string FromStage { get; private set; } = null!;
    public string ToStage { get; private set; } = null!;

    /// <summary>CloseReason string when ToStage is ClosedWon/ClosedLost; null for a plain advance.</summary>
    public string? Reason { get; private set; }
    public string? Notes { get; private set; }
    public Guid? ChangedByUserId { get; private set; }
    public DateTimeOffset ChangedAt { get; private set; }
    public string? ChangedByUserName { get; private set; }

    // EF Core constructor
    private OpportunityStageHistory() : base(OpportunityStageHistoryId.New()) { }

    private OpportunityStageHistory(
        OpportunityStageHistoryId id,
        TenantId tenantId,
        Guid businessUnitId,
        OpportunityId opportunityId,
        string fromStage,
        string toStage,
        string? reason,
        string? notes,
        Guid? changedByUserId,
        string? changedByUserName) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        OpportunityId = opportunityId;
        FromStage = fromStage;
        ToStage = toStage;
        Reason = reason;
        Notes = notes;
        ChangedByUserId = changedByUserId;
        ChangedByUserName = changedByUserName;
        ChangedAt = DateTimeOffset.UtcNow;
    }

    public static OpportunityStageHistory Create(
        TenantId tenantId,
        Guid businessUnitId,
        OpportunityId opportunityId,
        string fromStage,
        string toStage,
        string? reason = null,
        string? notes = null,
        Guid? changedByUserId = null,
        string? changedByUserName = null)
    {
        var history = new OpportunityStageHistory(
            OpportunityStageHistoryId.New(),
            tenantId, businessUnitId, opportunityId,
            fromStage, toStage, reason, notes, changedByUserId, changedByUserName);

        history.RaiseDomainEvent(new OpportunityStatusChanged(
            history.Id.Value,
            tenantId.Value,
            opportunityId.Value,
            businessUnitId,
            fromStage,
            toStage,
            reason,
            notes,
            changedByUserId,
            changedByUserName,
            history.ChangedAt));

        return history;
    }
}