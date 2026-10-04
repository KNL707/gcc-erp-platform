namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record TenantReportingCurrencyId(Guid Value)
{
    public static TenantReportingCurrencyId New() => new(Guid.NewGuid());
}
