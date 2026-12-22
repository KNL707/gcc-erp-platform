using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Entities;

public sealed class CustomerTaxRegistration : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public CustomerId CustomerId { get; private set; } = null!;
    public TaxJurisdiction Jurisdiction { get; private set; }
    public TaxRegistrationKind Kind { get; private set; }
    public string Number { get; private set; } = null!;
    public DateOnly? ValidFrom { get; private set; }
    public DateOnly? ValidTo { get; private set; }
    public bool IsVerified { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private CustomerTaxRegistration() : base(Guid.NewGuid()) { }

    public static CustomerTaxRegistration Create(
        TenantId tenantId,
        CustomerId customerId,
        TaxJurisdiction jurisdiction,
        TaxRegistrationKind kind,
        string number,
        DateOnly? validFrom = null,
        DateOnly? validTo = null,
        bool isVerified = false)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new SalesDomainException("Tax registration number is required.");

        var trimmed = number.Trim();
        ValidateGccNumber(jurisdiction, kind, trimmed);

        if (validFrom is { } from && validTo is { } to && to < from)
            throw new SalesDomainException("ValidTo cannot be before ValidFrom.");

        return new CustomerTaxRegistration
        {
            TenantId = tenantId,
            CustomerId = customerId,
            Jurisdiction = jurisdiction,
            Kind = kind,
            Number = trimmed,
            ValidFrom = validFrom,
            ValidTo = validTo,
            IsVerified = isVerified,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public bool IsValidOn(DateOnly documentDate)
    {
        if (ValidFrom is { } from && documentDate < from) return false;
        if (ValidTo is { } to && documentDate > to) return false;
        return true;
    }

    public void MarkVerified() => IsVerified = true;

    public static void ValidateGccNumber(TaxJurisdiction jurisdiction, TaxRegistrationKind kind, string number)
    {
        if (number.Length > 50)
            throw new SalesDomainException("Tax registration number cannot exceed 50 characters.");

        if (kind == TaxRegistrationKind.VatTrn && jurisdiction == TaxJurisdiction.UAE)
        {
            if (number.Any(c => !char.IsDigit(c)) || number.Length is < 5 or > 15)
                throw new SalesDomainException("UAE VAT TRN should be numeric (typically 15 digits).");
        }

        if (kind == TaxRegistrationKind.VatTrn && jurisdiction == TaxJurisdiction.KSA)
        {
            if (number.Length is < 10 or > 15)
                throw new SalesDomainException("KSA VAT number length is out of expected range.");
        }
    }
}
