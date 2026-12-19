using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Contact person on a Customer. Owned by Customer — no independent lifecycle.
/// </summary>
public sealed class CustomerContact : Entity<CustomerContactId>
{
    public string FullName { get; private set; } = null!;
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public bool IsPrimary { get; private set; }

    private CustomerContact() : base(CustomerContactId.New()) { }

    internal CustomerContact(
        CustomerContactId id,
        string fullName,
        string? email,
        string? phone,
        bool isPrimary) : base(id)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Contact full name is required.", nameof(fullName));

        FullName = fullName.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        IsPrimary = isPrimary;
    }

    internal void SetPrimary(bool isPrimary) => IsPrimary = isPrimary;

    internal void Update(string fullName, string? email, string? phone)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Contact full name is required.", nameof(fullName));
        FullName = fullName.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
    }
}

/// <summary>
/// Address on a Customer. Owned by Customer.
/// </summary>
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
/// Sales customer master (SLS-15B-1). Standalone commercial party; optional CRM account link.
/// Does not replace CRM Account — SourceCrmAccountId is a soft reference only.
/// </summary>
public sealed class Customer : AggregateRoot<CustomerId>
{
    private readonly List<CustomerContact> _contacts = [];
    private readonly List<CustomerAddress> _addresses = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string CustomerNumber { get; private set; } = null!;
    public string LegalName { get; private set; } = null!;
    public string? TradingName { get; private set; }
    public CustomerStatus Status { get; private set; }
    public Guid? SourceCrmAccountId { get; private set; }

    public decimal? CreditLimit { get; private set; }
    public string? PaymentTerms { get; private set; }
    public string? TaxRegistrationNumber { get; private set; }
    public string? DefaultCurrencyCode { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<CustomerContact> Contacts => _contacts.AsReadOnly();
    public IReadOnlyList<CustomerAddress> Addresses => _addresses.AsReadOnly();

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

    public void UpdateProfile(
        string legalName,
        string? tradingName,
        decimal? creditLimit,
        string? paymentTerms,
        string? taxRegistrationNumber,
        string? defaultCurrencyCode)
    {
        if (string.IsNullOrWhiteSpace(legalName))
            throw new ArgumentException("LegalName is required.", nameof(legalName));

        LegalName = legalName.Trim();
        TradingName = string.IsNullOrWhiteSpace(tradingName) ? null : tradingName.Trim();
        CreditLimit = creditLimit;
        PaymentTerms = string.IsNullOrWhiteSpace(paymentTerms) ? null : paymentTerms.Trim();
        TaxRegistrationNumber = string.IsNullOrWhiteSpace(taxRegistrationNumber) ? null : taxRegistrationNumber.Trim();
        DefaultCurrencyCode = string.IsNullOrWhiteSpace(defaultCurrencyCode)
            ? null
            : defaultCurrencyCode.Trim().ToUpperInvariant();
        Touch();
    }

    public void Activate()
    {
        Status = CustomerStatus.Active;
        Touch();
    }

    public void Deactivate()
    {
        Status = CustomerStatus.Inactive;
        Touch();
    }

    public void Block()
    {
        Status = CustomerStatus.Blocked;
        Touch();
    }

    public CustomerContactId AddContact(string fullName, string? email, string? phone, bool setAsPrimary = false)
    {
        if (setAsPrimary)
        {
            foreach (var c in _contacts)
                c.SetPrimary(false);
        }
        else if (_contacts.Count == 0)
        {
            setAsPrimary = true;
        }

        var contact = new CustomerContact(CustomerContactId.New(), fullName, email, phone, setAsPrimary);
        _contacts.Add(contact);
        Touch();
        return contact.Id;
    }

    public void SetPrimaryContact(CustomerContactId contactId)
    {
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
        if (setAsDefault)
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
        var target = _addresses.FirstOrDefault(a => a.Id == addressId)
            ?? throw new SalesDomainException($"Address '{addressId.Value}' not found on customer '{Id.Value}'.");

        foreach (var a in _addresses)
            a.SetDefault(a.Id == addressId);
        Touch();
    }

    private void Touch() => UpdatedAt = DateTimeOffset.UtcNow;
}
