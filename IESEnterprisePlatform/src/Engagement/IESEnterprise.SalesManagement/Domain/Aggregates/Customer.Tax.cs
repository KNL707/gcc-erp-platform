using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed partial class Customer
{
    public VatTreatment VatTreatment { get; private set; }

    public void SetVatTreatment(VatTreatment treatment)
    {
        EnsureEditable();
        VatTreatment = treatment;
        Touch();
        RaiseDomainEvent(new CustomerTaxProfileChanged(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void SeedLegacyTaxRegistrationNumber(string? number)
    {
        EnsureEditable();
        if (!string.IsNullOrWhiteSpace(TaxRegistrationNumber))
            return;
        if (string.IsNullOrWhiteSpace(number))
            return;
        TaxRegistrationNumber = number.Trim();
        Touch();
    }
}
