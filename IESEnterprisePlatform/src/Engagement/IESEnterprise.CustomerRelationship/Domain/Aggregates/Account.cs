using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>
/// A company or organisation that is a prospective or existing customer.
/// Note: Not a financial account — context distinguishes.
/// UBIQUITOUS_LANGUAGE: Always use "Account" not "Customer" or "Client" in CRM context.
///
/// Invariants:
/// - Name is required and cannot be empty
/// - AccountType cannot be changed to a lower tier without explicit domain method
/// </summary>
public sealed class Account : AggregateRoot<AccountId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public AccountType AccountType { get; private set; }
    public Industry Industry { get; private set; }
    public string? Website { get; private set; }
    public PhoneNumber? Phone { get; private set; }
    public EmailAddress? Email { get; private set; }
    public string? BillingCity { get; private set; }
    public string? BillingCountry { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastModifiedAt { get; private set; }

    // EF Core constructor
    private Account() : base(new AccountId(Guid.NewGuid())) { }

    private Account(
        AccountId id,
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        AccountType accountType,
        Industry industry) : base(id)
    {
        TenantId       = tenantId;
        BusinessUnitId = businessUnitId;
        Name           = name;
        AccountType    = accountType;
        Industry       = industry;
        IsActive       = true;
        CreatedAt      = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    public static Account Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        AccountType accountType,
        Industry industry = Industry.Unknown)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CrmDomainException("Account name is required.");

        if (businessUnitId == Guid.Empty)
            throw new CrmDomainException("BusinessUnitId is required for Account.");

        var account = new Account(
            AccountId.New(), tenantId, businessUnitId,
            name.Trim(), accountType, industry);

        account.RaiseDomainEvent(new AccountCreated(
            account.Id.Value, tenantId.Value, name,
            accountType.ToString(), DateTimeOffset.UtcNow));

        return account;
    }

    public void UpdateDetails(
        string name,
        Industry industry,
        string? website = null,
        string? billingCity = null,
        string? billingCountry = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CrmDomainException("Account name cannot be empty.");

        Name           = name.Trim();
        Industry       = industry;
        Website        = website?.Trim();
        BillingCity    = billingCity?.Trim();
        BillingCountry = billingCountry?.Trim();
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new AccountUpdated(
            Id.Value, TenantId.Value, Name, DateTimeOffset.UtcNow));
    }
    /// <summary>
    /// Updates the account's contact email and phone.
    /// Raises <see cref="AccountContactInfoUpdated"/> so downstream services
    /// (notification, communication) can react to contact detail changes.
    /// Either value may be null — callers may clear one without affecting the other
    /// by passing the existing value unchanged.
    /// </summary>
    public void SetContactInfo(EmailAddress? email, PhoneNumber? phone)
    {
        Email = email;
        Phone = phone;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new AccountContactInfoUpdated(
            Id.Value, TenantId.Value,
            email?.Value,
            phone?.Value,
            DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Promotes the account type to Customer.
    /// Idempotent — no-op and no event if already a Customer.
    /// Raises <see cref="AccountConvertedToCustomer"/> so SalesManagement can
    /// react to the Prospect → Customer transition independently of OpportunityWon.
    /// </summary>
    public void ConvertToCustomer()
    {
        if (AccountType == AccountType.Customer) return;

        AccountType = AccountType.Customer;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new AccountConvertedToCustomer(
            Id.Value, TenantId.Value, Name, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Deactivates the account. Idempotent — no-op and no event if already inactive.
    /// Raises <see cref="AccountDeactivated"/> so SalesManagement can suspend
    /// active pipeline entries and the UI can reflect the inactive state.
    /// </summary>
    public void Deactivate()
    {
        if (!IsActive) return;

        IsActive = false;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new AccountDeactivated(
            Id.Value, TenantId.Value, Name, DateTimeOffset.UtcNow));
    }

    public Guid? MergedIntoAccountId { get; private set; }

    /// <summary>
    /// Marks this Account as merged into a survivor. Sets IsActive=false
    /// directly (not via Deactivate()) — deliberate: Deactivate() raises its
    /// own AccountDeactivated event whose downstream contract (per v9's
    /// cross-context map) is "suspend open pipeline entries for THIS account."
    /// After a merge, this account's Opportunities have already been
    /// re-pointed to the survivor by the same handler, so firing that event
    /// here would be misleading (there's nothing left to suspend) — flagging
    /// this as an explicit decision, not an oversight, in case product wants
    /// AccountDeactivated fired anyway for audit-trail completeness.
    /// </summary>
    public void MarkMergedInto(Guid survivorAccountId, string survivorAccountName)
    {
        if (MergedIntoAccountId is not null)
            throw new CrmDomainException($"Account '{Id}' has already been merged.");
        if (survivorAccountId == Id.Value)
            throw new CrmDomainException("An account cannot be merged into itself.");

        MergedIntoAccountId = survivorAccountId;
        IsActive = false;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new AccountMerged(
            Id.Value, TenantId.Value, survivorAccountId, survivorAccountName, DateTimeOffset.UtcNow));
    }
}
