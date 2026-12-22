using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Entities;

public sealed class CustomerTaxExemption : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public CustomerId CustomerId { get; private set; } = null!;
    public string CertificateNumber { get; private set; } = null!;
    public string Reason { get; private set; } = null!;
    public string? IssuingBody { get; private set; }
    public DateOnly ValidFrom { get; private set; }
    public DateOnly ValidTo { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private CustomerTaxExemption() : base(Guid.NewGuid()) { }

    public static CustomerTaxExemption Create(
        TenantId tenantId,
        CustomerId customerId,
        string certificateNumber,
        string reason,
        DateOnly validFrom,
        DateOnly validTo,
        string? issuingBody = null)
    {
        if (string.IsNullOrWhiteSpace(certificateNumber))
            throw new SalesDomainException("Exemption certificate number is required.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new SalesDomainException("Exemption reason is required.");
        if (validTo < validFrom)
            throw new SalesDomainException("Exemption ValidTo cannot be before ValidFrom.");

        return new CustomerTaxExemption
        {
            TenantId = tenantId,
            CustomerId = customerId,
            CertificateNumber = certificateNumber.Trim(),
            Reason = reason.Trim(),
            IssuingBody = string.IsNullOrWhiteSpace(issuingBody) ? null : issuingBody.Trim(),
            ValidFrom = validFrom,
            ValidTo = validTo,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public bool IsActiveOn(DateOnly documentDate) =>
        documentDate >= ValidFrom && documentDate <= ValidTo;
}
