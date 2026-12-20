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
/// - ParentAccountId must not introduce a cycle (SLS-16a)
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

    /// <summary>
    /// Buyer tax registration number (UAE TRN / KSA VAT number, etc.).
    /// Nullable (Rule 5.24 / ADR-022). Snapshotted onto SalesOrder at confirmation.
    /// </summary>
    public string? TaxRegistrationNumber { get; private set; }

    /// <summary>SLS-16a — parent in account hierarchy. Null = top-level.</summary>
    public Guid? ParentAccountId { get; private set; }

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
    /// Sets or clears the buyer tax registration number (ADR-022).
    /// Pass null or whitespace to clear.
    /// </summary>
    public void SetTaxRegistrationNumber(string? taxRegistrationNumber)
    {
        if (string.IsNullOrWhiteSpace(taxRegistrationNumber))
        {
            TaxRegistrationNumber = null;
        }
        else
        {
            var trimmed = taxRegistrationNumber.Trim();
            if (trimmed.Length > 50)
                throw new CrmDomainException("Tax registration number cannot exceed 50 characters.");
            TaxRegistrationNumber = trimmed;
        }

        LastModifiedAt = DateTimeOffset.UtcNow;
    }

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

    public void ConvertToCustomer()
    {
        if (AccountType == AccountType.Customer) return;

        AccountType = AccountType.Customer;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new AccountConvertedToCustomer(
            Id.Value, TenantId.Value, Name, DateTimeOffset.UtcNow));
    }

    public void Deactivate()
    {
        if (!IsActive) return;

        IsActive = false;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new AccountDeactivated(
            Id.Value, TenantId.Value, Name, DateTimeOffset.UtcNow));
    }

    public Guid? MergedIntoAccountId { get; private set; }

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

    /// <summary>
    /// SLS-16a — set or clear parent account. Caller must supply the full ancestor
    /// chain of the proposed parent (including the parent itself) so the aggregate
    /// can reject cycles without loading the graph.
    /// Pass null parentAccountId to clear hierarchy.
    /// </summary>
    public void SetParent(Guid? parentAccountId, IReadOnlySet<Guid>? ancestorIdsOfParent)
    {
        if (parentAccountId is null)
        {
            ParentAccountId = null;
            LastModifiedAt = DateTimeOffset.UtcNow;
            return;
        }

        if (parentAccountId.Value == Guid.Empty)
            throw new CrmDomainException("ParentAccountId cannot be empty.");

        if (parentAccountId.Value == Id.Value)
            throw new CrmDomainException("An account cannot be its own parent.");

        if (ancestorIdsOfParent is not null && ancestorIdsOfParent.Contains(Id.Value))
            throw new CrmDomainException(
                "Setting this parent would create a cycle in the account hierarchy.");

        ParentAccountId = parentAccountId.Value;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }
}
