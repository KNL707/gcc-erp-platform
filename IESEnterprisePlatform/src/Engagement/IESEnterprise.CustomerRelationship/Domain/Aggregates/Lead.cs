using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>
/// An unqualified signal of potential interest from a prospective Account.
/// Becomes an Opportunity upon qualification.
/// UBIQUITOUS_LANGUAGE: "Lead" not "Prospect" or "Inquiry".
///
/// Lifecycle: New → Qualified (→ SalesManagement creates Opportunity)
///                → Disqualified
///
/// Invariants:
/// - Must have either an AccountId or sufficient contact info (name + email)
/// - Description is required
/// - Once qualified, cannot be re-qualified or disqualified
/// - Once disqualified, cannot be qualified
/// - QualifyLead publishes LeadQualified — consumed cross-context by SalesManagement
/// </summary>
public sealed class Lead : AggregateRoot<LeadId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public AccountId? AccountId { get; private set; }
    public ContactId? ContactId { get; private set; }
    public string Description { get; private set; } = null!;
    public LeadSource Source { get; private set; }
    public LeadStatus Status { get; private set; }
    public string? DisqualificationReason { get; private set; }
    public Guid? QualifiedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? QualifiedAt { get; private set; }
    public DateTimeOffset? DisqualifiedAt { get; private set; }

    // EF Core constructor
    private Lead() : base(new LeadId(Guid.NewGuid())) { }

    private Lead(
        LeadId id,
        TenantId tenantId,
        Guid businessUnitId,
        AccountId? accountId,
        ContactId? contactId,
        string description,
        LeadSource source) : base(id)
    {
        TenantId       = tenantId;
        BusinessUnitId = businessUnitId;
        AccountId      = accountId;
        ContactId      = contactId;
        Description    = description;
        Source         = source;
        Status         = LeadStatus.New;
        CreatedAt      = DateTimeOffset.UtcNow;
    }

    public static Lead Create(
        TenantId tenantId,
        Guid businessUnitId,
        string description,
        LeadSource source,
        AccountId? accountId = null,
        ContactId? contactId = null)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new CrmDomainException("Lead description is required.");

        var lead = new Lead(
            LeadId.New(), tenantId, businessUnitId,
            accountId, contactId, description.Trim(), source);

        lead.RaiseDomainEvent(new LeadCreated(
            lead.Id.Value, tenantId.Value, accountId?.Value,
            description, source.ToString(), DateTimeOffset.UtcNow));

        return lead;
    }

    /// <summary>
    /// Qualifies the Lead — marks it ready to become an Opportunity.
    /// Raises LeadQualified which is consumed by SalesManagement via Outbox.
    /// AccountId is required for qualification.
    /// </summary>
    public void Qualify(Guid qualifiedByUserId, AccountId accountId)
    {
        if (Status == LeadStatus.Qualified)
            throw new LeadAlreadyQualifiedException(Id);

        if (Status == LeadStatus.Disqualified)
            throw new CrmDomainException(
                $"Lead '{Id}' is disqualified and cannot be qualified.");

        AccountId         = accountId;
        Status            = LeadStatus.Qualified;
        QualifiedByUserId = qualifiedByUserId;
        QualifiedAt       = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new LeadQualified(
            Id.Value, TenantId.Value, accountId.Value,
            ContactId?.Value, Description, Source.ToString(),
            qualifiedByUserId, DateTimeOffset.UtcNow));
    }

    /// <summary>Disqualifies the Lead with a reason.</summary>
    public void Disqualify(string reason)
    {
        if (Status == LeadStatus.Qualified)
            throw new CrmDomainException(
                $"Lead '{Id}' is already qualified and cannot be disqualified.");

        if (Status == LeadStatus.Disqualified)
            throw new LeadAlreadyDisqualifiedException(Id);

        if (string.IsNullOrWhiteSpace(reason))
            throw new CrmDomainException("Disqualification reason is required.");

        Status                  = LeadStatus.Disqualified;
        DisqualificationReason  = reason.Trim();
        DisqualifiedAt          = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new LeadDisqualified(
            Id.Value, TenantId.Value, reason, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Converts this Qualified Lead into an Opportunity.
    /// Raises LeadConverted event to cross-context boundary (SalesManagement).
    /// Must only be called after Lead.Qualify().
    /// </summary>
    public void ConvertToOpportunity(Guid opportunityId, string opportunityTitle)
    {
        if (Status != LeadStatus.Qualified)
            throw new CrmDomainException(
                $"Lead '{Id}' must be Qualified before conversion. Current status: {Status}");

        if (AccountId is null)
            throw new CrmDomainException(
                $"Lead '{Id}' must have an associated Account to convert to Opportunity.");

        RaiseDomainEvent(new LeadConverted(
            Id.Value,
            opportunityId,
            TenantId.Value,
            AccountId.Value,
            ContactId?.Value,
            opportunityTitle,
            BusinessUnitId,
            DateTimeOffset.UtcNow));
    }
}

public enum LeadStatus
{
    New           = 1,
    Qualified     = 2,
    Disqualified  = 3,
}
