using DocumentFormat.OpenXml.Office2010.Excel;
using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>
/// Represents a qualified sales prospect (from a Lead) with specific deal characteristics.
/// Created when a Lead is qualified and moved to Sales pipeline for closure.
/// </summary>
public sealed class Opportunity : AggregateRoot<OpportunityId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public LeadId LeadId { get; private set; } = null!;
    public AccountId AccountId { get; private set; } = null!;
    public ContactId? ContactId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public OpportunityStatus Status { get; private set; }
    public CloseReason? CloseReason { get; private set; }
    public string? CloseNotes { get; private set; }
    public Guid? ClosedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    public decimal? EstimatedValue { get; private set; }
    public string? Currency { get; private set; }
    public DateTimeOffset? ExpectedCloseDate { get; private set; }
    public Guid? AssignedToUserId { get; private set; }
    public string? AssignedToUserName { get; private set; }

    /// <summary>User | AiAgent | System — null means pre-provenance / treat as User in UI.</summary>
    public string? ChangeOrigin { get; private set; }

    /// <summary>Chat pending-action id or workflow step id.</summary>
    public Guid? AiCorrelationId { get; private set; }

    /// <summary>
    /// Applies write provenance when the write is AI/system attributed. No-op for null or User origin.
    /// </summary>
    public void ApplyProvenance(IESEnterprise.Platform.SharedKernel.Provenance.WriteProvenance? provenance)
    {
        if (provenance is null) return;
        if (provenance.Origin == IESEnterprise.Platform.SharedKernel.Provenance.ChangeOrigin.User)
            return;

        ChangeOrigin = provenance.Origin;
        if (provenance.CorrelationId is Guid cid)
            AiCorrelationId = cid;
    }

    private Opportunity() : base(new OpportunityId(Guid.NewGuid())) { }

    private Opportunity(
        OpportunityId id,
        TenantId tenantId,
        Guid businessUnitId,
        LeadId leadId,
        AccountId accountId,
        ContactId? contactId,
        string title,
        string description,
        decimal? estimatedValue,
        string? currency,
        DateTimeOffset? expectedCloseDate) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        LeadId = leadId;
        AccountId = accountId;
        ContactId = contactId;
        Title = title;
        Description = description;
        Status = OpportunityStatus.Prospecting;
        CreatedAt = DateTimeOffset.UtcNow;
        EstimatedValue = estimatedValue;
        Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.ToUpperInvariant();
        ExpectedCloseDate = expectedCloseDate;
    }

    /// <summary>
    /// Creates a new Opportunity from a qualified Lead.
    /// Description defaults to <paramref name="title"/> only when <paramref name="description"/> is blank.
    /// Prefer passing the lead's Description so conversion preserves intake notes.
    /// </summary>
    public static Opportunity CreateFromLead(
        LeadId leadId,
        TenantId tenantId,
        Guid businessUnitId,
        AccountId accountId,
        ContactId? contactId,
        string title,
        decimal? estimatedValue = null,
        string? currency = null,
        DateTimeOffset? expectedCloseDate = null,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new CrmDomainException("Opportunity title is required.");

        var titleTrimmed = title.Trim();
        var descriptionTrimmed = string.IsNullOrWhiteSpace(description)
            ? titleTrimmed
            : description.Trim();

        var opportunity = new Opportunity(
            OpportunityId.New(),
            tenantId,
            businessUnitId,
            leadId,
            accountId,
            contactId,
            titleTrimmed,
            descriptionTrimmed,
            estimatedValue,
            currency,
            expectedCloseDate);

        opportunity.RaiseDomainEvent(new OpportunityCreated(
            opportunity.Id.Value,
            tenantId.Value,
            leadId.Value,
            accountId.Value,
            contactId?.Value,
            titleTrimmed,
            businessUnitId,
            DateTimeOffset.UtcNow,
            estimatedValue,
            string.IsNullOrWhiteSpace(currency) ? null : currency.ToUpperInvariant()));

        return opportunity;
    }

    public void UpdateValue(
        decimal? estimatedValue,
        string? currency,
        DateTimeOffset? expectedCloseDate)
    {
        EstimatedValue = estimatedValue;
        Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.ToUpperInvariant();
        ExpectedCloseDate = expectedCloseDate;
    }

    public void AssignTo(Guid assignedToUserId, string assignedToUserName, Guid assignedByUserId)
    {
        var previousUserId = AssignedToUserId;
        AssignedToUserId = assignedToUserId;
        AssignedToUserName = assignedToUserName;

        RaiseDomainEvent(new OpportunityAssigned(
            Id.Value,
            TenantId.Value,
            BusinessUnitId,
            previousUserId,
            assignedToUserId,
            assignedToUserName,
            assignedByUserId,
            DateTimeOffset.UtcNow));
    }

    public void AdvanceStage(OpportunityStatus nextStatus)
    {
        if (IsClosedWon() || IsClosedLost())
            throw new CrmDomainException(
                $"Opportunity '{Id}' is already closed and cannot advance.");

        if (!IsValidTransition(Status, nextStatus))
            throw new CrmDomainException(
                $"Cannot transition from '{Status}' to '{nextStatus}'.");

        var previousStatus = Status;
        Status = nextStatus;

        RaiseDomainEvent(new OpportunityStageAdvanced(
            Id.Value,
            TenantId.Value,
            AccountId.Value,
            previousStatus.ToString(),
            nextStatus.ToString(),
            DateTimeOffset.UtcNow));
    }

    public void MarkWon(CloseReason reason, string? notes = null, Guid? closedByUserId = null)
    {
        if (IsClosedWon() || IsClosedLost())
            throw new CrmDomainException(
                $"Opportunity '{Id}' is already closed and cannot be marked as won.");

        Status = OpportunityStatus.ClosedWon;
        CloseReason = reason;
        CloseNotes = notes?.Trim();
        ClosedByUserId = closedByUserId;
        ClosedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new OpportunityWon(
            Id.Value,
            TenantId.Value,
            AccountId.Value,
            LeadId.Value,
            ContactId?.Value,
            reason.ToString(),
            notes,
            closedByUserId,
            DateTimeOffset.UtcNow));
    }

    public void MarkLost(CloseReason reason, string? notes = null, Guid? closedByUserId = null)
    {
        if (IsClosedWon() || IsClosedLost())
            throw new CrmDomainException(
                $"Opportunity '{Id}' is already closed and cannot be marked as lost.");

        Status = OpportunityStatus.ClosedLost;
        CloseReason = reason;
        CloseNotes = notes?.Trim();
        ClosedByUserId = closedByUserId;
        ClosedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new OpportunityLost(
            Id.Value,
            TenantId.Value,
            AccountId.Value,
            LeadId.Value,
            ContactId?.Value,
            reason.ToString(),
            notes,
            closedByUserId,
            DateTimeOffset.UtcNow));
    }

    private bool IsClosedWon() => Status == OpportunityStatus.ClosedWon;
    private bool IsClosedLost() => Status == OpportunityStatus.ClosedLost;

    private static bool IsValidTransition(OpportunityStatus from, OpportunityStatus to)
    {
        return (from, to) switch
        {
            (OpportunityStatus.Prospecting, OpportunityStatus.Qualification) => true,
            (OpportunityStatus.Prospecting, OpportunityStatus.ClosedLost) => true,
            (OpportunityStatus.Qualification, OpportunityStatus.Proposal) => true,
            (OpportunityStatus.Qualification, OpportunityStatus.ClosedLost) => true,
            (OpportunityStatus.Proposal, OpportunityStatus.Negotiation) => true,
            (OpportunityStatus.Proposal, OpportunityStatus.ClosedLost) => true,
            (OpportunityStatus.Negotiation, OpportunityStatus.ClosedWon) => true,
            (OpportunityStatus.Negotiation, OpportunityStatus.ClosedLost) => true,
            _ => false
        };
    }

    public void ReassignAccount(AccountId newAccountId)
    {
        if (newAccountId.Value == AccountId.Value)
            throw new CrmDomainException($"Opportunity '{Id}' is already assigned to Account '{newAccountId}'.");

        var previousAccountId = AccountId;
        AccountId = newAccountId;

        RaiseDomainEvent(new OpportunityReassigned(
            Id.Value, TenantId.Value, previousAccountId.Value, newAccountId.Value, DateTimeOffset.UtcNow));
    }

    public void ReassignContact(ContactId newContactId)
    {
        if (ContactId is null)
            throw new CrmDomainException($"Opportunity '{Id}' has no Contact to reassign.");
        if (newContactId.Value == ContactId.Value)
            throw new CrmDomainException($"Opportunity '{Id}' is already assigned to Contact '{newContactId}'.");

        var previousContactId = ContactId.Value;
        ContactId = newContactId;

        RaiseDomainEvent(new OpportunityContactReassigned(
            Id.Value, TenantId.Value, previousContactId, newContactId.Value, DateTimeOffset.UtcNow));
    }
}
