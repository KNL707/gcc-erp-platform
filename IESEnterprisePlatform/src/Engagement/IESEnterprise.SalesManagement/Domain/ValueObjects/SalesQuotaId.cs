namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record SalesQuotaId(Guid Value)
{
    public static SalesQuotaId New() => new(Guid.NewGuid());
}

public enum QuotaSubjectType
{
    User = 0,
    Territory = 1
}

public enum QuotaPeriodType
{
    Month = 0,
    Quarter = 1
}
