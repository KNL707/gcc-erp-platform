namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record TerritoryAccountAssignmentId(Guid Value)
{
    public static TerritoryAccountAssignmentId New() => new(Guid.NewGuid());
}
