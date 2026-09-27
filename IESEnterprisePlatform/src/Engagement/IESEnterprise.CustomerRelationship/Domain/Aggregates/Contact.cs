using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>
/// A named individual associated with an Account.
/// UBIQUITOUS_LANGUAGE: "Contact" not "Person" or "Individual".
///
/// Invariants:
/// - Must be associated with an Account
/// - FullName is required
/// - Email must be valid if provided
/// </summary>
public sealed class Contact : AggregateRoot<ContactId>
{
    public TenantId TenantId { get; private set; } = null!;
    public AccountId AccountId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string? JobTitle { get; private set; }
    public EmailAddress? Email { get; private set; }
    public PhoneNumber? Phone { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsPrimary { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // WA-2 (Productivity Gap Closure Plan, Track 5) — additive, nullable,
    // rule 5.24 pattern. Deliberately a plain string, NOT the PhoneNumber
    // VO used by `Phone` above: a contact's WhatsApp-registered number
    // frequently differs from their primary business phone in practice
    // (personal device vs. desk line), and forcing PhoneNumber's validation
    // onto a channel-specific field would reject legitimate WhatsApp
    // numbers that don't match whatever shape Phone enforces.
    //
    // WhatsAppOptIn defaults false — opt-IN, not opt-out, matching this
    // project's established consent-first posture elsewhere (ADR-002/
    // GDPR-consent culture referenced in the Mobile Extension plan, even
    // though that plan's own ConsentStatus field was never actually built
    // — confirmed by inspecting this file directly, not assumed. No
    // pre-existing consent infrastructure is being reused here because
    // none exists on this aggregate today.)
    public string? WhatsAppNumber { get; private set; }
    public bool WhatsAppOptIn { get; private set; }

    // Tags applied to this contact — e.g. via workflow TagContact steps.
    // Backing field per EF owned-collection pattern (consistent with
    // WorkflowCampaign._steps / ._transitions in CampaignManagement).
    private readonly List<string> _tags = [];
    public IReadOnlyList<string> Tags => _tags.AsReadOnly();

    // EF Core constructor
    private Contact() : base(new ContactId(Guid.NewGuid())) { }

    private Contact(
    ContactId id, TenantId tenantId, AccountId accountId, Guid businessUnitId,
    string firstName, string lastName, string? jobTitle,
    EmailAddress? email, PhoneNumber? phone, bool isPrimary,
    string? whatsAppNumber = null, bool whatsAppOptIn = false) : base(id)
    {
        TenantId = tenantId;
        AccountId = accountId;
        BusinessUnitId = businessUnitId;
        FirstName = firstName;
        LastName = lastName;
        JobTitle = jobTitle;
        Email = email;
        Phone = phone;
        IsPrimary = isPrimary;
        IsActive = true;
        CreatedAt = DateTimeOffset.UtcNow;
        WhatsAppNumber = string.IsNullOrWhiteSpace(whatsAppNumber) ? null : whatsAppNumber.Trim();
        WhatsAppOptIn = whatsAppOptIn;
    }

    public static Contact Create(
        TenantId tenantId,
        AccountId accountId,
        Guid businessUnitId,
        string firstName,
        string lastName,
        string? jobTitle = null,
        EmailAddress? email = null,
        PhoneNumber? phone = null,
        bool isPrimary = false,
        string? whatsAppNumber = null,
        bool whatsAppOptIn = false)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new CrmDomainException("Contact first name is required.");
        if (string.IsNullOrWhiteSpace(lastName))
            throw new CrmDomainException("Contact last name is required.");

        var contact = new Contact(
            ContactId.New(), tenantId, accountId, businessUnitId,
            firstName.Trim(), lastName.Trim(), jobTitle?.Trim(),
            email, phone, isPrimary,
            whatsAppNumber, whatsAppOptIn);

        contact.RaiseDomainEvent(new ContactCreated(
            contact.Id.Value, accountId.Value, tenantId.Value,
            contact.FullName, email?.Value ?? string.Empty,
            DateTimeOffset.UtcNow));

        return contact;
    }

    public void UpdateDetails(
        string firstName,
        string lastName,
        string? jobTitle,
        EmailAddress? email,
        PhoneNumber? phone)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new CrmDomainException("First name cannot be empty.");
        if (string.IsNullOrWhiteSpace(lastName))
            throw new CrmDomainException("Last name cannot be empty.");

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        JobTitle = jobTitle?.Trim();
        Email = email;
        Phone = phone;
    }

    /// <summary>
    /// Sets this contact's WhatsApp number and opt-in status. Deliberately
    /// separate from UpdateDetails() rather than folded into it — WhatsApp
    /// preferences are a distinct, channel-specific concern a rep or the
    /// contact themself may update independently of name/email/phone edits.
    /// No domain event — informational field update, same rationale as
    /// Lead.UpdateDetails()/Opportunity.UpdateValue() (rule 5.24-adjacent).
    ///
    /// CALLER RESPONSIBILITY: this method does NOT enforce Meta's WhatsApp
    /// Business Platform opt-in requirements (e.g. documented consent
    /// before business-initiated messaging) — it only persists whatever
    /// the caller asserts. Any UI/API layer built on top of this should
    /// require actual, auditable consent capture before setting
    /// optIn=true; that consent-capture flow is out of scope for this
    /// domain-layer change and does not exist yet.
    /// </summary>
    public void SetWhatsAppPreferences(string? whatsAppNumber, bool optIn)
    {
        WhatsAppNumber = string.IsNullOrWhiteSpace(whatsAppNumber) ? null : whatsAppNumber.Trim();
        WhatsAppOptIn = optIn;
    }

    public void Deactivate() => IsActive = false;

    /// <summary>
    /// Applies a tag to this contact. Idempotent — re-applying an existing
    /// tag (case-insensitive) is a no-op and raises no event, so duplicate
    /// delivery of ContactTagRequested (at-least-once outbox) is safe.
    /// </summary>
    public void AddTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return;

        var normalized = tag.Trim();
        if (_tags.Any(t => string.Equals(t, normalized, StringComparison.OrdinalIgnoreCase)))
            return; // already tagged — idempotent no-op

        _tags.Add(normalized);

        RaiseDomainEvent(new ContactTagged(
            Id.Value, TenantId.Value, normalized, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Reassigns this Contact to a different Account. Used by MergeAccountsHandler
    /// when the Contact's current Account has been merged into a survivor.
    /// Unlike Create()'s AccountId (immutable at construction in the original
    /// design intent), this is an explicit, event-raising state change — distinct
    /// from Lead/Opportunity's Link*() methods, which are silent by design.
    /// </summary>
    public void ReassignAccount(AccountId newAccountId)
    {
        if (newAccountId.Value == AccountId.Value)
            throw new CrmDomainException($"Contact '{Id}' is already assigned to Account '{newAccountId}'.");

        var previousAccountId = AccountId;
        AccountId = newAccountId;

        RaiseDomainEvent(new ContactReassigned(
            Id.Value, TenantId.Value, previousAccountId.Value, newAccountId.Value, DateTimeOffset.UtcNow));
    }

    public Guid? MergedIntoContactId { get; private set; }

    /// <summary>
    /// Marks this Contact as merged into a survivor. Sets IsActive=false
    /// directly, mirroring Account.MarkMergedInto's reasoning — this Contact's
    /// Lead/Opportunity references have already been re-pointed by the same
    /// handler before this is called, so there's nothing left "active" about it.
    /// </summary>
    public void MarkMergedInto(Guid survivorContactId, string survivorContactName)
    {
        if (MergedIntoContactId is not null)
            throw new CrmDomainException($"Contact '{Id}' has already been merged.");
        if (survivorContactId == Id.Value)
            throw new CrmDomainException("A contact cannot be merged into itself.");

        MergedIntoContactId = survivorContactId;
        IsActive = false;

        RaiseDomainEvent(new ContactMerged(
            Id.Value, TenantId.Value, survivorContactId, survivorContactName, DateTimeOffset.UtcNow));
    }

}