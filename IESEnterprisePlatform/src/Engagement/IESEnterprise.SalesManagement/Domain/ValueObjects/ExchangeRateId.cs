namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record ExchangeRateId(Guid Value)
{
    public static ExchangeRateId New() => new(Guid.NewGuid());
}
