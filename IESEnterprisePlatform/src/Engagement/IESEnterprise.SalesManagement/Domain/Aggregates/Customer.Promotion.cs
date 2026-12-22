using IESEnterprise.SalesManagement.Domain.DomainEvents;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>CM-10 — promotion event helper on Customer partial.</summary>
public sealed partial class Customer
{
    public void RaisePromotedFromAccount()
    {
        if (SourceCrmAccountId is null || SourceCrmAccountId == Guid.Empty)
            return;

        RaiseDomainEvent(new CustomerPromotedFromAccount(
            Id.Value,
            TenantId.Value,
            SourceCrmAccountId.Value,
            CustomerNumber,
            LegalName,
            DateTimeOffset.UtcNow));
    }
}
