using IESEnterprise.CustomerRelationship.Application.Queries;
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

    public string? TaxRegistrationNumber { get; private set; }
    public Guid? ParentAccountId { get; private set; }

    public LegalForm LegalForm { get; private set; }
    public int? EstablishedYear { get; private set; }
    public EmployeeBand EmployeeBand { get; private set; }
    public OwnershipType OwnershipType { get; private set; }
    public AccountTier AccountTier { get; private set; }
    public string? IsicCode { get; private set; }
    public decimal? AnnualRevenueAmount { get; private set; }
    public string? AnnualRevenueCurrency { get; private set; }
    public int? AnnualRevenueAsOfYear { get; private set; }
    public RevenueSource AnnualRevenueSource { get; private set; }
    public Guid? OwnerUserId { get; private set; }
    public LeadSource? AccountSource { get; private set; }
    public Guid? SalesTerritoryId { get; private set; }
    public AccountRoles Roles { get; private set; }
    public Guid? CreatedByUserId { get; private set; }
    public Guid? LastModifiedByUserId { get; private set; }
    public DateTimeOffset? LastActivityAt { get; private set; }

    private Account() : base(new AccountId(Guid.NewGuid())) { }

    private Account(
        AccountId id,
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        AccountType accountType,
        Industry industry) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        Name = name;
        AccountType = accountType;
        Industry = industry;
        IsActive = true;
        CreatedAt = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;
        LegalForm = LegalForm.Unknown;
        EmployeeBand = EmployeeBand.Unknown;
        OwnershipType = OwnershipType.Unknown;
        AccountTier = AccountTier.Unknown;
        AnnualRevenueSource = RevenueSource.Unknown;
        Roles = DeriveRolesFromType(accountType);
    }

    public static Account Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        AccountType accountType,
        Industry industry = Industry.Unknown,
        Guid? createdByUserId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CrmDomainException("Account name is required.");
        if (businessUnitId == Guid.Empty)
            throw new CrmDomainException("BusinessUnitId is required for Account.");

        var account = new Account(
            AccountId.New(), tenantId, businessUnitId,
            name.Trim(), accountType, industry);
        account.CreatedByUserId = createdByUserId;
        account.LastModifiedByUserId = createdByUserId;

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
        string? billingCountry = null,
        Guid? modifiedByUserId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CrmDomainException("Account name cannot be empty.");
        Name = name.Trim();
        Industry = industry;
        Website = website?.Trim();
        BillingCity = billingCity?.Trim();
        BillingCountry = billingCountry?.Trim();
        Touch(modifiedByUserId);
        RaiseDomainEvent(new AccountUpdated(
            Id.Value, TenantId.Value, Name, DateTimeOffset.UtcNow));
    }

    public void UpdateProfile(
        LegalForm legalForm,
        int? establishedYear,
        EmployeeBand employeeBand,
        OwnershipType ownershipType,
        AccountTier accountTier,
        string? isicCode,
        Guid? modifiedByUserId = null)
    {
        if (establishedYear is { } y && (y < 1800 || y > DateTime.UtcNow.Year + 1))
            throw new CrmDomainException("EstablishedYear is out of range.");
        if (isicCode is not null)
        {
            isicCode = isicCode.Trim();
            if (isicCode.Length > 16)
                throw new CrmDomainException("IsicCode cannot exceed 16 characters.");
            if (isicCode.Length == 0) isicCode = null;
        }
        LegalForm = legalForm;
        EstablishedYear = establishedYear;
        EmployeeBand = employeeBand;
        OwnershipType = ownershipType;
        AccountTier = accountTier;
        IsicCode = isicCode;
        Touch(modifiedByUserId);
    }

    public void SetAnnualRevenue(
        decimal? amount,
        string? currencyCode,
        int? asOfYear,
        RevenueSource source,
        Guid? modifiedByUserId = null)
    {
        if (amount is { } a && a < 0)
            throw new CrmDomainException("Annual revenue cannot be negative.");
        if (amount is not null)
        {
            if (string.IsNullOrWhiteSpace(currencyCode))
                throw new CrmDomainException("Currency is required when annual revenue is set.");
            currencyCode = currencyCode.Trim().ToUpperInvariant();
            if (currencyCode.Length is < 3 or > 3)
                throw new CrmDomainException("Currency must be a 3-letter ISO code.");
        }
        if (asOfYear is { } y && (y < 1900 || y > DateTime.UtcNow.Year + 1))
            throw new CrmDomainException("AnnualRevenueAsOfYear is out of range.");

        AnnualRevenueAmount = amount;
        AnnualRevenueCurrency = amount is null ? null : currencyCode;
        AnnualRevenueAsOfYear = amount is null ? null : asOfYear;
        AnnualRevenueSource = amount is null ? RevenueSource.Unknown : source;
        Touch(modifiedByUserId);
    }

    public void AssignOwner(Guid? ownerUserId, Guid? modifiedByUserId = null)
    {
        if (ownerUserId == Guid.Empty)
            ownerUserId = null;
        if (OwnerUserId == ownerUserId)
            return;
        var previous = OwnerUserId;
        OwnerUserId = ownerUserId;
        Touch(modifiedByUserId);
        RaiseDomainEvent(new AccountOwnerChanged(
            Id.Value, TenantId.Value, previous, ownerUserId, DateTimeOffset.UtcNow));
    }

    public void SetAccountSource(LeadSource? source, Guid? modifiedByUserId = null)
    {
        AccountSource = source;
        Touch(modifiedByUserId);
    }

    public void AssignTerritory(Guid? salesTerritoryId, Guid? modifiedByUserId = null)
    {
        if (salesTerritoryId == Guid.Empty)
            salesTerritoryId = null;
        SalesTerritoryId = salesTerritoryId;
        Touch(modifiedByUserId);
    }

    public void SetRoles(AccountRoles roles, Guid? modifiedByUserId = null)
    {
        Roles = roles;
        if (roles.HasFlag(AccountRoles.Customer))
            AccountType = AccountType.Customer;
        else if (roles.HasFlag(AccountRoles.Partner))
            AccountType = AccountType.Partner;
        else if (roles.HasFlag(AccountRoles.Vendor))
            AccountType = AccountType.Vendor;
        else if (roles.HasFlag(AccountRoles.Prospect) || roles == AccountRoles.None)
            AccountType = AccountType.Prospect;
        Touch(modifiedByUserId);
    }

    public void RecordLastActivityAt(DateTimeOffset at)
    {
        if (LastActivityAt is { } existing && existing >= at)
            return;
        LastActivityAt = at;
    }

    public void SetTaxRegistrationNumber(string? taxRegistrationNumber)
    {
        if (string.IsNullOrWhiteSpace(taxRegistrationNumber))
            TaxRegistrationNumber = null;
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
        Roles |= AccountRoles.Customer;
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
        if (ancestorIdsOfParent is not null)
        {
            if (ancestorIdsOfParent.Contains(Id.Value))
                throw new CrmDomainException(
                    "Setting this parent would create a cycle in the account hierarchy.");
            // CM-3 — depth cap (self would sit at ancestors.Count + 1 levels from root)
            if (ancestorIdsOfParent.Count >= AccountHierarchyLimits.MaxDepth)
                throw new CrmDomainException(
                    $"Account hierarchy cannot exceed {AccountHierarchyLimits.MaxDepth} levels.");
        }
        ParentAccountId = parentAccountId.Value;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    private void Touch(Guid? modifiedByUserId)
    {
        LastModifiedAt = DateTimeOffset.UtcNow;
        if (modifiedByUserId is not null)
            LastModifiedByUserId = modifiedByUserId;
    }

    private static AccountRoles DeriveRolesFromType(AccountType type) => type switch
    {
        AccountType.Customer => AccountRoles.Customer,
        AccountType.Partner => AccountRoles.Partner,
        AccountType.Vendor => AccountRoles.Vendor,
        _ => AccountRoles.Prospect
    };
}
