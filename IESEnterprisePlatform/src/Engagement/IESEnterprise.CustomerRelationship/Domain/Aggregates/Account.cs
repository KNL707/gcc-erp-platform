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

    public void SetContactInfo(EmailAddress? email, PhoneNumber? phone)
    {
        Email          = email;
        Phone          = phone;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    public void ConvertToCustomer()
    {
        if (AccountType == AccountType.Customer) return;
        AccountType    = AccountType.Customer;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    public void Deactivate()
    {
        IsActive       = false;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }
}
