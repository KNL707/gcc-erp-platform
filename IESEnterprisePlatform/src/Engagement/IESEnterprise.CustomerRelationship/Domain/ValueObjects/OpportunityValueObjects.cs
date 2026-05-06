namespace IESEnterprise.CustomerRelationship.Domain.ValueObjects;

// ── Strongly-typed IDs ────────────────────────────────────────────────────────

public sealed record OpportunityId
{
    public Guid Value { get; }
    public OpportunityId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("OpportunityId cannot be empty.", nameof(value));
        Value = value;
    }
    public static OpportunityId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

// ── OpportunityStatus ──────────────────────────────────────────────────────────

/// <summary>
/// Pipeline stage for an Opportunity in the CRM Context.
/// Later managed by SalesManagement context via SalesStage.
///
/// Lifecycle: Prospecting → Qualification → Proposal → Negotiation → Closed Won
///                       ↘────────────────────────────────────────→ Closed Lost
/// </summary>
public enum OpportunityStatus
{
    Prospecting    = 1,
    Qualification  = 2,
    Proposal       = 3,
    Negotiation    = 4,
    ClosedWon      = 5,
    ClosedLost     = 6,
}

// ── CloseReason ───────────────────────────────────────────────────────────────

/// <summary>
/// Reason code for closing an Opportunity as Won or Lost.
/// </summary>
public enum CloseReason
{
    Unknown                   = 0,
    CompetitorWon             = 1,
    CustomerDecision          = 2,
    DeadlineNotMet            = 3,
    DesperatelyWanted         = 4,
    InternalBudgetCut         = 5,
    NotEnoughBudget           = 6,
    ObjectionsNotOvercome     = 7,
    PromisedToBuyer           = 8,
    RepeatedContactsUnwilling = 9,
    SalesPersonChanged        = 10,
    SomeonesElseQuote         = 11,
    Uneducated                = 12,
}
