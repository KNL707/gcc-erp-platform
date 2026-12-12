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

    // New contact fields (Session 1) — all nullable for backward compat with existing DB rows
    public string? FirstName { get; private set; }
    public string? LastName { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? Company { get; private set; }
    public string? JobTitle { get; private set; }
    public string? Country { get; private set; }
    public string? City { get; private set; }
    public decimal? EstimatedBudget { get; private set; }
    public LeadPriority Priority { get; private set; }

    // WA-2 (Productivity Gap Closure Plan, Track 5) — additive, nullable,
    // rule 5.24 pattern. Plain string (not a VO) to match the existing
    // string-typed Phone/Email fields on this aggregate, not Contact's
    // PhoneNumber VO. WhatsAppOptIn defaults false — see Contact.cs's
    // SetWhatsAppPreferences() doc comment for the same opt-in-not-opt-out
    // rationale; it applies identically here.
    public string? WhatsAppNumber { get; private set; }
    public bool WhatsAppOptIn { get; private set; }

    // Qualification-stage fields (Phase 2, Session 6) — set via SetQualificationDetails(),
    // not at Create() time. See Lead.SetQualificationDetails() for rationale.
    public int? ReadinessScore { get; private set; }
    public LeadPurchaseLikelihood? PurchaseLikelihood { get; private set; }

    // Set when this Lead was created from a CampaignResponseRecorded event —
    // a real, indexed column so CampaignResponseRecordedConsumer's idempotency
    // check no longer has to string-scan Description for a "ResponseId=..."
    // marker (see CampaignResponseRecordedConsumer.cs). Null for every Lead
    // created any other way (manual entry, import, etc). Nullable/never set
    // after creation — purely provenance, not something a rep edits.
    public Guid? CampaignResponseId { get; private set; }

    /// <summary>User | AiAgent | System — null means pre-provenance / treat as User in UI.</summary>
    public string? ChangeOrigin { get; private set; }

    /// <summary>Chat pending-action id or workflow step id.</summary>
    public Guid? AiCorrelationId { get; private set; }

    // EF Core constructor
    private Lead() : base(new LeadId(Guid.NewGuid())) { }

    private Lead(
        LeadId id,
        TenantId tenantId,
        Guid businessUnitId,
        AccountId? accountId,
        ContactId? contactId,
        string description,
        LeadSource source,
        string? firstName,
        string? lastName,
        string? email,
        string? phone,
        string? company,
        string? jobTitle,
        string? country,
        string? city,
        decimal? estimatedBudget,
        LeadPriority priority,
        Guid? campaignResponseId,
        string? whatsAppNumber,
        bool whatsAppOptIn) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        AccountId = accountId;
        ContactId = contactId;
        Description = description;
        Source = source;
        Status = LeadStatus.New;
        CreatedAt = DateTimeOffset.UtcNow;
        FirstName = firstName;
        LastName = lastName;
        Email = email;
        Phone = phone;
        Company = company;
        JobTitle = jobTitle;
        Country = country;
        City = city;
        EstimatedBudget = estimatedBudget;
        Priority = priority;
        CampaignResponseId = campaignResponseId;
        WhatsAppNumber = whatsAppNumber;
        WhatsAppOptIn = whatsAppOptIn;
    }

    public static Lead Create(
        TenantId tenantId,
        Guid businessUnitId,
        string description,
        LeadSource source,
        AccountId? accountId = null,
        ContactId? contactId = null,
        // new optional contact fields:
        string? firstName = null,
        string? lastName = null,
        string? email = null,
        string? phone = null,
        string? company = null,
        string? jobTitle = null,
        string? country = null,
        string? city = null,
        decimal? estimatedBudget = null,
        LeadPriority priority = LeadPriority.Medium,
        // Set only by CampaignResponseRecordedConsumer's SystemCreateLeadHandler
        // when this Lead originates from a campaign response. Null for every
        // other caller.
        Guid? campaignResponseId = null,
        // WA-2 — added at the END of the optional-param list per rule 5.24,
        // so every existing caller (there are several across CRM Enhancement
        // Sessions 1-5) keeps compiling unchanged.
        string? whatsAppNumber = null,
        bool whatsAppOptIn = false)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new CrmDomainException("Lead description is required.");

        var lead = new Lead(
            LeadId.New(), tenantId, businessUnitId,
            accountId, contactId, description.Trim(), source,
            string.IsNullOrWhiteSpace(firstName) ? null : firstName.Trim(),
            string.IsNullOrWhiteSpace(lastName) ? null : lastName.Trim(),
            string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            string.IsNullOrWhiteSpace(company) ? null : company.Trim(),
            string.IsNullOrWhiteSpace(jobTitle) ? null : jobTitle.Trim(),
            string.IsNullOrWhiteSpace(country) ? null : country.Trim(),
            string.IsNullOrWhiteSpace(city) ? null : city.Trim(),
            estimatedBudget,
            priority,
            campaignResponseId,
            string.IsNullOrWhiteSpace(whatsAppNumber) ? null : whatsAppNumber.Trim(),
            whatsAppOptIn);

        lead.RaiseDomainEvent(new LeadCreated(
            lead.Id.Value, tenantId.Value, accountId?.Value,
            description, source.ToString(), DateTimeOffset.UtcNow,
            firstName, lastName, email, company));

        return lead;
    }

    // Lead.cs
    public void UpdateDetails(
        string? firstName, string? lastName, string? email, string? phone,
        string? company, string? jobTitle, decimal? estimatedBudget,
        // WA-2 — appended at the end, optional, rule 5.24. Existing callers
        // of UpdateDetails() (pre-WA-2) keep compiling with no changes.
        string? whatsAppNumber = null, bool? whatsAppOptIn = null)
    {
        FirstName = string.IsNullOrWhiteSpace(firstName) ? null : firstName.Trim();
        LastName = string.IsNullOrWhiteSpace(lastName) ? null : lastName.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        Company = string.IsNullOrWhiteSpace(company) ? null : company.Trim();
        JobTitle = string.IsNullOrWhiteSpace(jobTitle) ? null : jobTitle.Trim();
        EstimatedBudget = estimatedBudget;

        // whatsAppOptIn is `bool?` here (unlike Contact's plain `bool`)
        // specifically so UpdateDetails() can distinguish "caller didn't
        // touch WhatsApp settings" (null → leave WhatsAppOptIn as-is) from
        // "caller explicitly set it to false" (false → turn it off). A
        // plain `bool` parameter can't express that distinction and would
        // silently reset WhatsAppOptIn to false on every unrelated details
        // edit — flagged explicitly rather than repeating that mistake.
        if (whatsAppNumber is not null)
            WhatsAppNumber = string.IsNullOrWhiteSpace(whatsAppNumber) ? null : whatsAppNumber.Trim();
        if (whatsAppOptIn.HasValue)
            WhatsAppOptIn = whatsAppOptIn.Value;
        // No domain event — informational fields, same pattern as UpdateValue()
    }

    /// <summary>
    /// Applies write provenance from the ambient API accessor when the write is AI/system attributed.
    /// No-op for null or User origin. Does not raise domain events.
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

    /// <summary>
    /// Links an Account to this Lead without requiring qualification.
    /// Used by ConvertLeadHandler when a new Account is created at conversion time.
    /// No domain event — internal state link only.
    /// </summary>
    public void LinkAccount(AccountId accountId)
    {
        if (AccountId is not null)
            throw new CrmDomainException($"Lead '{Id}' already has an Account linked.");

        AccountId = accountId;
    }

    /// <summary>
    /// Links a Contact to this Lead without requiring qualification.
    /// Mirrors LinkAccount — used when an existing Contact is associated with a
    /// Lead after creation (e.g. a rep matches the lead to a known person later).
    /// No domain event — internal state link only.
    /// </summary>
    public void LinkContact(ContactId contactId)
    {
        if (ContactId is not null)
            throw new CrmDomainException($"Lead '{Id}' already has a Contact linked.");

        ContactId = contactId;
    }

    /// <summary>
    /// Sets the qualification-stage readiness score and purchase likelihood for this Lead.
    /// Deliberately separate from Lead.Create() and from Qualify() — these are working
    /// fields a rep sets while assessing the lead, not part of intake or the formal
    /// Qualify state transition. Idempotent — can be called repeatedly as the rep
    /// updates their assessment. No domain event raised — same pattern as
    /// Opportunity.UpdateValue(): informational fields, not state-transition events.
    /// </summary>
    public void SetQualificationDetails(int? readinessScore, LeadPurchaseLikelihood? purchaseLikelihood)
    {
        if (readinessScore is < 0 or > 100)
            throw new CrmDomainException("Readiness score must be between 0 and 100.");

        ReadinessScore = readinessScore;
        PurchaseLikelihood = purchaseLikelihood;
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

        AccountId = accountId;
        Status = LeadStatus.Qualified;
        QualifiedByUserId = qualifiedByUserId;
        QualifiedAt = DateTimeOffset.UtcNow;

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

        Status = LeadStatus.Disqualified;
        DisqualificationReason = reason.Trim();
        DisqualifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new LeadDisqualified(
            Id.Value, TenantId.Value, reason, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Converts this Qualified Lead into an Opportunity.
    /// Raises LeadConverted event to cross-context boundary (SalesManagement).
    /// Must only be called after Lead.Qualify().
    /// </summary>
    public void ConvertToOpportunity(Guid opportunityId, string opportunityTitle, decimal? estimatedValue = null)
    {
        if (Status != LeadStatus.Qualified)
            throw new CrmDomainException($"Lead '{Id}' must be Qualified before conversion. Current status: {Status}");
        if (AccountId is null)
            throw new CrmDomainException($"Lead '{Id}' must have an associated Account to convert to Opportunity.");

        Status = LeadStatus.Converted;

        RaiseDomainEvent(new LeadConverted(
            Id.Value, opportunityId, TenantId.Value, AccountId.Value, ContactId?.Value,
            opportunityTitle, BusinessUnitId, DateTimeOffset.UtcNow,
            estimatedValue, ReadinessScore, PurchaseLikelihood?.ToString()));
    }

    /// <summary>
    /// Reassigns this Lead to a different Account as a consequence of an
    /// Account merge. Distinct from LinkAccount() — that method throws if
    /// AccountId is already set (first-time link only); this explicitly
    /// REPLACES an existing AccountId and raises an event, since it represents
    /// a real change to the Lead's provenance, not an initial association.
    /// </summary>
    public void ReassignAccount(AccountId newAccountId)
    {
        if (AccountId is null)
            throw new CrmDomainException($"Lead '{Id}' has no Account to reassign — use LinkAccount() instead.");
        if (newAccountId.Value == AccountId.Value)
            throw new CrmDomainException($"Lead '{Id}' is already assigned to Account '{newAccountId}'.");

        var previousAccountId = AccountId.Value;
        AccountId = newAccountId;

        RaiseDomainEvent(new LeadReassigned(
            Id.Value, TenantId.Value, previousAccountId, newAccountId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Reassigns this Lead to a different Contact as a consequence of a
    /// Contact merge (Track 7 — DD-2.5). Mirrors ReassignAccount's reasoning:
    /// distinct from LinkContact() (first-time link only, throws if already
    /// set) — this explicitly replaces an existing ContactId and raises an
    /// event, since it represents a real provenance change, not an initial link.
    /// </summary>
    public void ReassignContact(ContactId newContactId)
    {
        if (ContactId is null)
            throw new CrmDomainException($"Lead '{Id}' has no Contact to reassign — use LinkContact() instead.");
        if (newContactId.Value == ContactId.Value)
            throw new CrmDomainException($"Lead '{Id}' is already assigned to Contact '{newContactId}'.");

        var previousContactId = ContactId.Value;
        ContactId = newContactId;

        RaiseDomainEvent(new LeadContactReassigned(
            Id.Value, TenantId.Value, previousContactId, newContactId.Value, DateTimeOffset.UtcNow));
    }
}

public enum LeadStatus
{
    New = 1,
    Qualified = 2,
    Disqualified = 3,
    Converted = 4
}

public enum LeadPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
}

/// <summary>
/// Sales rep's assessed likelihood that a qualifying Lead will result in a purchase.
/// Deliberately a separate enum from LeadPriority even though same shape (Low/Medium/High) —
/// different concept (urgency-to-work vs. likelihood-to-close), kept independently
/// extensible so adding e.g. a "VeryHigh" likelihood value doesn't affect Priority.
/// </summary>
public enum LeadPurchaseLikelihood
{
    Low = 1,
    Medium = 2,
    High = 3,
}