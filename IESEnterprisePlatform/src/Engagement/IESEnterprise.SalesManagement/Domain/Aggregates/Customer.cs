using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>Contact person on a Customer. Owned by Customer — no independent lifecycle.</summary>
public sealed class CustomerContact : Entity<CustomerContactId>
{
    public string FullName { get; private set; } = null!;
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public bool IsPrimary { get; private set; }
    public ContactUsage Usage { get; private set; }

    private CustomerContact() : base(CustomerContactId.New()) { }

    internal CustomerContact(
        CustomerContactId id,
        string fullName,
        string? email,
        string? phone,
        bool isPrimary,
        ContactUsage usage = ContactUsage.General) : base(id)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Contact full name is required.", nameof(fullName));

        FullName = fullName.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        IsPrimary = isPrimary;
        Usage = usage;
    }

    internal void SetPrimary(bool isPrimary) => IsPrimary = isPrimary;

    internal void Update(string fullName, string? email, string? phone, ContactUsage? usage = null)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Contact full name is required.", nameof(fullName));
        FullName = fullName.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        if (usage is not null)
            Usage = usage.Value;
    }
}

/// <summary>Site / address on a Customer (CM-4 site-use roles).</summary>
public sealed class CustomerAddress : Entity<CustomerAddressId>
{
    public CustomerAddressType AddressType { get; private set; }
    public string Line1 { get; private set; } = null!;
    public string? Line2 { get; private set; }
    public string? City { get; private set; }
    public string? Region { get; private set; }
    public string? PostalCode { get; private set; }
    public string CountryCode { get; private set; } = null!;
    public bool IsDefault { get; private set; }

    private CustomerAddress() : base(CustomerAddressId.New()) { }

    internal CustomerAddress(
        CustomerAddressId id,
        CustomerAddressType addressType,
        string line1,
        string? line2,
        string? city,
        string? region,
        string? postalCode,
        string countryCode,
        bool isDefault) : base(id)
    {
        if (string.IsNullOrWhiteSpace(line1))
            throw new ArgumentException("Address line1 is required.", nameof(line1));
        if (string.IsNullOrWhiteSpace(countryCode))
            throw new ArgumentException("Country code is required.", nameof(countryCode));

        AddressType = addressType;
        Line1 = line1.Trim();
        Line2 = string.IsNullOrWhiteSpace(line2) ? null : line2.Trim();
        City = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
        Region = string.IsNullOrWhiteSpace(region) ? null : region.Trim();
        PostalCode = string.IsNullOrWhiteSpace(postalCode) ? null : postalCode.Trim();
        CountryCode = countryCode.Trim().ToUpperInvariant();
        IsDefault = isDefault;
    }

    internal void SetDefault(bool isDefault) => IsDefault = isDefault;
}

/// <summary>
/// Sales customer master (SLS-15B / SLS-16b / CM-4).
/// Invariants: LegalName required; Merged is terminal for edits; hierarchy depth capped;
/// at most one default Billing and one default Shipping site.
/// </summary>
public sealed class Customer : AggregateRoot<CustomerId>
{
    private readonly List<CustomerContact> _contacts = [];
    private readonly List<CustomerAddress> _addresses = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string CustomerNumber { get; private set; } = null!;
    public string LegalName { get; private set; } = null!;
    public string? LegalNameAr { get; private set; }
    public string? TradingName { get; private set; }
    public string? PreferredLanguage { get; private set; }
    public CustomerStatus Status { get; private set; }
    public Guid? SourceCrmAccountId { get; private set; }

    public decimal? CreditLimit { get; private set; }
    public string? PaymentTerms { get; private set; }
    public string? TaxRegistrationNumber { get; private set; }
    public string? DefaultCurrencyCode { get; private set; }

    public Guid? ParentCustomerId { get; private set; }

    public bool OrderBlock { get; private set; }
    public bool DeliveryBlock { get; private set; }
    public bool BillingBlock { get; private set; }
    public string? CommercialBlockReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<CustomerContact> Contacts => _contacts.AsReadOnly();
    public IReadOnlyList<CustomerAddress> Addresses => _addresses.AsReadOnly();
    public Guid? MergedIntoCustomerId { get; private set; }

    private Customer() : base(CustomerId.New()) { }

    private Customer(
        CustomerId id,
        TenantId tenantId,
        Guid businessUnitId,
        string customerNumber,
        string legalName,
        string? tradingName,
        Guid? sourceCrmAccountId,
        DateTimeOffset now) : base(id)
    {
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(customerNumber))
            throw new ArgumentException("CustomerNumber is required.", nameof(customerNumber));
        if (string.IsNullOrWhiteSpace(legalName))
            throw new ArgumentException("LegalName is required.", nameof(legalName));

        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        CustomerNumber = customerNumber.Trim();
        LegalName = legalName.Trim();
        TradingName = string.IsNullOrWhiteSpace(tradingName) ? null : tradingName.Trim();
        SourceCrmAccountId = sourceCrmAccountId;
        Status = CustomerStatus.Active;
        PreferredLanguage = "en";
        OrderBlock = false;
        DeliveryBlock = false;
        BillingBlock = false;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public static Customer Create(
        TenantId tenantId,
        Guid businessUnitId,
        string customerNumber,
        string legalName,
        string? tradingName = null,
        Guid? sourceCrmAccountId = null,
        DateTimeOffset? now = null)
    {
        return new Customer(
            CustomerId.New(),
            tenantId,
            businessUnitId,
            customerNumber,
            legalName,
            tradingName,
            sourceCrmAccountId,
            now ?? DateTimeOffset.UtcNow);
    }

    public static Customer CreateFromCrmAccount(
        TenantId tenantId,
        Guid businessUnitId,
        string customerNumber,
        Guid sourceCrmAccountId,
        string legalName,
        string? tradingName = null,
        DateTimeOffset? now = null)
    {
        if (sourceCrmAccountId == Guid.Empty)
            throw new ArgumentException("SourceCrmAccountId is required.", nameof(sourceCrmAccountId));

        return Create(tenantId, businessUnitId, customerNumber, legalName, tradingName, sourceCrmAccountId, now);
    }

    /// <summary>CM-4 — merged customers are terminal for commercial edits.</summary>
    public void EnsureEditable()
    {
        if (Status == CustomerStatus.Merged || MergedIntoCustomerId is not null)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' is merged and cannot be edited.");
    }

    public void UpdateProfile(
        string legalName,
        string? tradingName,
        decimal? creditLimit,
        string? paymentTerms,
        string? taxRegistrationNumber,
        string? defaultCurrencyCode,
        string? legalNameAr = null,
        string? preferredLanguage = null)
    {
        EnsureEditable();
        if (string.IsNullOrWhiteSpace(legalName))
            throw new ArgumentException("LegalName is required.", nameof(legalName));

        LegalName = legalName.Trim();
        TradingName = string.IsNullOrWhiteSpace(tradingName) ? null : tradingName.Trim();
        LegalNameAr = string.IsNullOrWhiteSpace(legalNameAr) ? null : legalNameAr.Trim();
        if (preferredLanguage is not null)
        {
            var lang = preferredLanguage.Trim().ToLowerInvariant();
            PreferredLanguage = lang is "en" or "ar" ? lang : throw new SalesDomainException(
                "PreferredLanguage must be 'en' or 'ar'.");
        }
        CreditLimit = creditLimit;
        PaymentTerms = string.IsNullOrWhiteSpace(paymentTerms) ? null : paymentTerms.Trim();
        TaxRegistrationNumber = string.IsNullOrWhiteSpace(taxRegistrationNumber) ? null : taxRegistrationNumber.Trim();
        DefaultCurrencyCode = string.IsNullOrWhiteSpace(defaultCurrencyCode)
            ? null
            : defaultCurrencyCode.Trim().ToUpperInvariant();
        Touch();
    }

    public void MarkMergedInto(Guid survivorCustomerId, string survivorLegalName)
    {
        if (survivorCustomerId == Guid.Empty)
            throw new ArgumentException("Survivor is required.", nameof(survivorCustomerId));
        if (survivorCustomerId == Id.Value)
            throw new SalesDomainException("Cannot merge a customer into itself.");
        if (MergedIntoCustomerId is not null)
            throw new SalesDomainException($"Customer '{Id.Value}' has already been merged.");

        MergedIntoCustomerId = survivorCustomerId;
        Status = CustomerStatus.Merged;
        UpdatedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new CustomerMerged(
            Id.Value,
            TenantId.Value,
            survivorCustomerId,
            survivorLegalName,
            DateTimeOffset.UtcNow));
    }

    public void Activate()
    {
        EnsureEditable();
        Status = CustomerStatus.Active;
        Touch();
    }

    public void Deactivate()
    {
        EnsureEditable();
        Status = CustomerStatus.Inactive;
        Touch();
    }

    public void Block()
    {
        EnsureEditable();
        Status = CustomerStatus.Blocked;
        Touch();
    }

    public void SetParent(Guid? parentCustomerId, IReadOnlySet<Guid>? ancestorIdsOfParent)
    {
        EnsureEditable();
        if (parentCustomerId is null)
        {
            ParentCustomerId = null;
            Touch();
            return;
        }

        if (parentCustomerId.Value == Guid.Empty)
            throw new SalesDomainException("ParentCustomerId cannot be empty.");

        if (parentCustomerId.Value == Id.Value)
            throw new SalesDomainException("A customer cannot be its own parent.");

        if (ancestorIdsOfParent is not null)
        {
            if (ancestorIdsOfParent.Contains(Id.Value))
                throw new SalesDomainException(
                    "Setting this parent would create a cycle in the customer hierarchy.");
            if (ancestorIdsOfParent.Count >= CustomerHierarchyLimits.MaxDepth)
                throw new SalesDomainException(
                    $"Customer hierarchy cannot exceed {CustomerHierarchyLimits.MaxDepth} levels.");
        }

        ParentCustomerId = parentCustomerId.Value;
        Touch();
    }

    public void SetCommercialBlocks(
        bool orderBlock,
        bool deliveryBlock,
        bool billingBlock,
        string? reason = null)
    {
        EnsureEditable();
        OrderBlock = orderBlock;
        DeliveryBlock = deliveryBlock;
        BillingBlock = billingBlock;
        CommercialBlockReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Touch();
    }

    public void ClearCommercialBlocks()
    {
        EnsureEditable();
        OrderBlock = false;
        DeliveryBlock = false;
        BillingBlock = false;
        CommercialBlockReason = null;
        Touch();
    }

    public bool IsCommerciallyBlocked =>
        Status == CustomerStatus.Blocked || OrderBlock || DeliveryBlock || BillingBlock;

    public void EnsureNotBlockedForIssue()
    {
        if (Status == CustomerStatus.Merged)
            throw new SalesDomainException($"Customer '{CustomerNumber}' is merged and cannot have quotes issued.");
        if (Status == CustomerStatus.Blocked)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' is blocked and cannot have quotes issued." +
                (CommercialBlockReason is { } r ? $" Reason: {r}" : ""));
        if (OrderBlock)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' has an Order block and cannot have quotes issued." +
                (CommercialBlockReason is { } r ? $" Reason: {r}" : ""));
        if (BillingBlock)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' has a Billing block and cannot have quotes issued." +
                (CommercialBlockReason is { } r ? $" Reason: {r}" : ""));
    }

    public void EnsureNotBlockedForConfirm()
    {
        if (Status == CustomerStatus.Merged)
            throw new SalesDomainException($"Customer '{CustomerNumber}' is merged and cannot confirm orders.");
        if (Status == CustomerStatus.Blocked)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' is blocked and cannot confirm orders." +
                (CommercialBlockReason is { } r ? $" Reason: {r}" : ""));
        if (OrderBlock)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' has an Order block and cannot confirm orders." +
                (CommercialBlockReason is { } r ? $" Reason: {r}" : ""));
        if (DeliveryBlock)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' has a Delivery block and cannot confirm orders." +
                (CommercialBlockReason is { } r ? $" Reason: {r}" : ""));
        if (BillingBlock)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' has a Billing block and cannot confirm orders." +
                (CommercialBlockReason is { } r ? $" Reason: {r}" : ""));
    }

    public CustomerContactId AddContact(
        string fullName,
        string? email,
        string? phone,
        bool setAsPrimary = false,
        ContactUsage usage = ContactUsage.General)
    {
        EnsureEditable();
        if (setAsPrimary)
        {
            foreach (var c in _contacts)
                c.SetPrimary(false);
        }
        else if (_contacts.Count == 0)
        {
            setAsPrimary = true;
        }

        var contact = new CustomerContact(
            CustomerContactId.New(), fullName, email, phone, setAsPrimary, usage);
        _contacts.Add(contact);
        Touch();
        return contact.Id;
    }

    public void SetPrimaryContact(CustomerContactId contactId)
    {
        EnsureEditable();
        var target = _contacts.FirstOrDefault(c => c.Id == contactId)
            ?? throw new SalesDomainException($"Contact '{contactId.Value}' not found on customer '{Id.Value}'.");

        foreach (var c in _contacts)
            c.SetPrimary(c.Id == contactId);
        Touch();
    }

    public CustomerAddressId AddAddress(
        CustomerAddressType addressType,
        string line1,
        string? line2,
        string? city,
        string? region,
        string? postalCode,
        string countryCode,
        bool setAsDefault = false)
    {
        EnsureEditable();
        // Default is scoped per commercial site type (Billing / Shipping)
        if (setAsDefault && addressType is CustomerAddressType.Billing or CustomerAddressType.Shipping)
        {
            foreach (var a in _addresses.Where(x => x.AddressType == addressType))
                a.SetDefault(false);
        }
        else if (setAsDefault)
        {
            foreach (var a in _addresses)
                a.SetDefault(false);
        }
        else if (_addresses.Count == 0)
        {
            setAsDefault = true;
        }

        var address = new CustomerAddress(
            CustomerAddressId.New(), addressType, line1, line2, city, region, postalCode, countryCode, setAsDefault);
        _addresses.Add(address);
        Touch();
        return address.Id;
    }

    public void SetDefaultAddress(CustomerAddressId addressId)
    {
        EnsureEditable();
        var target = _addresses.FirstOrDefault(a => a.Id == addressId)
            ?? throw new SalesDomainException($"Address '{addressId.Value}' not found on customer '{Id.Value}'.");

        if (target.AddressType is CustomerAddressType.Billing or CustomerAddressType.Shipping)
        {
            foreach (var a in _addresses.Where(x => x.AddressType == target.AddressType))
                a.SetDefault(a.Id == addressId);
        }
        else
        {
            foreach (var a in _addresses)
                a.SetDefault(a.Id == addressId);
        }
        Touch();
    }

    private void Touch() => UpdatedAt = DateTimeOffset.UtcNow;
}
