namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record StageProbabilityConfigId(Guid Value)
{
    public static StageProbabilityConfigId New() => new(Guid.NewGuid());
}
