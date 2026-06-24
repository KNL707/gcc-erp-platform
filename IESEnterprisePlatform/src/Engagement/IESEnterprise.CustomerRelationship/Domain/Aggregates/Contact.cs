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

    // Tags applied to this contact — e.g. via workflow TagContact steps.
    // Backing field per EF owned-collection pattern (consistent with
    // WorkflowCampaign._steps / ._transitions in CampaignManagement).
    private readonly List<string> _tags = [];
    public IReadOnlyList<string> Tags => _tags.AsReadOnly();

    // EF Core constructor
    private Contact() : base(new ContactId(Guid.NewGuid())) { }

    private Contact(
        ContactId id,
        TenantId tenantId,
        AccountId accountId,
        Guid businessUnitId,
        string firstName,
        string lastName,
        string? jobTitle,
        EmailAddress? email,
        PhoneNumber? phone,
        bool isPrimary) : base(id)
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
        bool isPrimary = false)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new CrmDomainException("Contact first name is required.");
        if (string.IsNullOrWhiteSpace(lastName))
            throw new CrmDomainException("Contact last name is required.");

        var contact = new Contact(
            ContactId.New(), tenantId, accountId, businessUnitId,
            firstName.Trim(), lastName.Trim(), jobTitle?.Trim(),
            email, phone, isPrimary);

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
}