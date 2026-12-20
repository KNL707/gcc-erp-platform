using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;

namespace IESEnterprise.SalesManagement.Application.Services;

public sealed record TerritoryRouteResult(Guid SalesTerritoryId, Guid? OwnerUserId, Guid RuleId, string RuleName);

/// <summary>SLS-18 — first matching rule by ascending Priority wins.</summary>
public sealed class TerritoryRoutingEvaluator(ITerritoryAssignmentRuleRepository rules)
{
    public async Task<TerritoryRouteResult?> EvaluateAsync(
        Guid tenantIdValue,
        Guid businessUnitId,
        string? country,
        string? city,
        string? company,
        CancellationToken ct)
    {
        var tenantId = new TenantId(tenantIdValue);
        var active = await rules.ListActiveByBusinessUnitAsync(businessUnitId, tenantId, ct);
        var ordered = active.OrderBy(r => r.Priority).ThenBy(r => r.CreatedAt);

        foreach (var rule in ordered)
        {
            if (rule.Matches(country, city, company))
                return new TerritoryRouteResult(
                    rule.TargetSalesTerritoryId,
                    rule.DefaultOwnerUserId,
                    rule.Id.Value,
                    rule.Name);
        }

        return null;
    }
}
