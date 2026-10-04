using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>
/// Represents a qualified sales prospect (from a Lead) with specific deal characteristics.
/// Created when a Lead is qualified and moved to Sales pipeline for closure.
///
/// UBIQUITOUS_LANGUAGE: "Opportunity" (not "Deal" or "Pipeline").
///
/// Lifecycle: Prospecting → Qualification → Proposal → Negotiation → Closed Won
///                                                                 ↘ Closed Lost
///
/// Invariants:
/// - Must have an associated Account
/// - Must have an associated Contact (from Lead)
/// - Description is required
/// - Status transition follows the pipeline stages
/// - Cannot advance to Closed Won/Lost from Invalid stages
/// - Cannot advance if already closed
/// - CloseReason required when closed
///
/// This aggregate remains in CRM context for lifecycle management.
/// SalesManagement context extends it with SalesStage, SalesRepresentative, Quote, etc. via events.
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

    // New value fields (Session 2) — all nullable for backward compat with existing DB rows
    public decimal? EstimatedValue { get; private set; }
    public string? Currency { get; private set; }  // "AED", "SAR", "BHD", "USD"
    public DateTimeOffset? ExpectedCloseDate { get; private set; }
    public Guid? AssignedToUserId { get; private set; }
    public string? AssignedToUserName { get; private set; }


    // EF Core constructor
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
    /// Called by ConvertLeadCommand after Lead.Qualify is confirmed.
    /// </summary>
    public static Opportunity CreateFromLead(
        LeadId leadId,
        TenantId tenantId,
        Guid businessUnitId,
        AccountId accountId,
        ContactId? contactId,
        string title,
        // new optional value fields:
        decimal? estimatedValue = null,
        string? currency = null,
        DateTimeOffset? expectedCloseDate = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new CrmDomainException("Opportunity title is required.");

        var opportunity = new Opportunity(
            OpportunityId.New(),
            tenantId,
            businessUnitId,
            leadId,
            accountId,
            contactId,
            title.Trim(),
            title.Trim(), // Description mirrors title initially
            estimatedValue,
            currency,
            expectedCloseDate);

        opportunity.RaiseDomainEvent(new OpportunityCreated(
            opportunity.Id.Value,
            tenantId.Value,
            leadId.Value,
            accountId.Value,
            contactId?.Value,
            title,
            businessUnitId,
            DateTimeOffset.UtcNow,
            estimatedValue,
            string.IsNullOrWhiteSpace(currency) ? null : currency.ToUpperInvariant(),
            expectedCloseDate));

        return opportunity;
    }

    /// <summary>
    /// Updates the financial value fields on the Opportunity.
    /// FC-1 decision reversal: value / currency / expected close date are lifecycle-relevant
    /// for forecasting. Raises OpportunityValueChanged only when a field actually changes.
    /// </summary>
    public void UpdateValue(
        decimal? estimatedValue,
        string? currency,
        DateTimeOffset? expectedCloseDate)
    {
        var normalizedCurrency = string.IsNullOrWhiteSpace(currency) ? null : currency.ToUpperInvariant();

        var changed =
            EstimatedValue != estimatedValue
            || Currency != normalizedCurrency
            || ExpectedCloseDate != expectedCloseDate;

        EstimatedValue = estimatedValue;
        Currency = normalizedCurrency;
        ExpectedCloseDate = expectedCloseDate;

        if (!changed)
            return;

        RaiseDomainEvent(new OpportunityValueChanged(
            Id.Value,
            TenantId.Value,
            BusinessUnitId,
            EstimatedValue,
            Currency,
            ExpectedCloseDate,
            DateTimeOffset.UtcNow));
    }
    
    /// <summary>
    /// Assigns (or reassigns) the Opportunity to a user. AssignedToUserName is
    /// captured at the moment of assignment (denormalized) rather than resolved
    /// on read, so display never depends on the viewer's permissions and stays
    /// accurate even if the user is later renamed or deactivated.
    /// </summary>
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

    /// <summary>
    /// Advances the Opportunity to the next pipeline stage.
    /// Follows valid transitions: Prospecting → Qualification → Proposal → Negotiation → Closed Won/Lost
    /// </summary>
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
            DateTimeOffset.UtcNow,
            EstimatedValue,
            Currency,
            ExpectedCloseDate));
    }

    /// <summary>
    /// Marks the Opportunity as Closed Won with a specific reason.
    /// </summary>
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
            DateTimeOffset.UtcNow,
            EstimatedValue,
            Currency,
            ExpectedCloseDate));
    }

    /// <summary>
    /// Marks the Opportunity as Closed Lost with a specific reason.
    /// </summary>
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
            DateTimeOffset.UtcNow,
            EstimatedValue,
            Currency,
            ExpectedCloseDate));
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

    /// <summary>
    /// Reassigns this Opportunity to a different Account as a consequence of
    /// an Account merge. AccountId is non-nullable on Opportunity (required at
    /// CreateFromLead) — this is the only method that changes it post-creation.
    /// </summary>
    public void ReassignAccount(AccountId newAccountId)
    {
        if (newAccountId.Value == AccountId.Value)
            throw new CrmDomainException($"Opportunity '{Id}' is already assigned to Account '{newAccountId}'.");

        var previousAccountId = AccountId;
        AccountId = newAccountId;

        RaiseDomainEvent(new OpportunityReassigned(
            Id.Value, TenantId.Value, previousAccountId.Value, newAccountId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Reassigns this Opportunity to a different Contact as a consequence of
    /// a Contact merge. ContactId is nullable on Opportunity — reassignment
    /// only makes sense when one is already set; if null, there's nothing to
    /// reassign (this Opportunity was never linked to the loser Contact in
    /// the first place, so GetByContactIdAsync wouldn't have returned it).
    /// </summary>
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
