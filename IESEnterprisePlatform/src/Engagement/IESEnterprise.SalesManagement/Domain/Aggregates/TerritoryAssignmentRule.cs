using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// SLS-18 — priority-ordered rule that maps lead signals → SalesTerritory (+ optional owner).
/// Match fields are optional; null means "any". Country/city compared case-insensitive.
/// </summary>
public sealed class TerritoryAssignmentRule : AggregateRoot<TerritoryAssignmentRuleId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public int Priority { get; private set; }
    public bool IsActive { get; private set; }

    /// <summary>ISO country or free-text region; null = wildcard.</summary>
    public string? MatchCountry { get; private set; }
    public string? MatchCity { get; private set; }
    /// <summary>Substring match on company name (case-insensitive).</summary>
    public string? MatchCompanyContains { get; private set; }

    public Guid TargetSalesTerritoryId { get; private set; }
    public Guid? DefaultOwnerUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private TerritoryAssignmentRule() : base(TerritoryAssignmentRuleId.New()) { }

    private TerritoryAssignmentRule(
        TerritoryAssignmentRuleId id,
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        int priority,
        Guid targetSalesTerritoryId,
        string? matchCountry,
        string? matchCity,
        string? matchCompanyContains,
        Guid? defaultOwnerUserId) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        Name = name;
        Priority = priority;
        IsActive = true;
        TargetSalesTerritoryId = targetSalesTerritoryId;
        MatchCountry = matchCountry;
        MatchCity = matchCity;
        MatchCompanyContains = matchCompanyContains;
        DefaultOwnerUserId = defaultOwnerUserId;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public static TerritoryAssignmentRule Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        int priority,
        Guid targetSalesTerritoryId,
        string? matchCountry = null,
        string? matchCity = null,
        string? matchCompanyContains = null,
        Guid? defaultOwnerUserId = null)
    {
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        if (targetSalesTerritoryId == Guid.Empty)
            throw new ArgumentException("TargetSalesTerritoryId is required.", nameof(targetSalesTerritoryId));

        return new TerritoryAssignmentRule(
            TerritoryAssignmentRuleId.New(),
            tenantId,
            businessUnitId,
            name.Trim(),
            priority,
            targetSalesTerritoryId,
            string.IsNullOrWhiteSpace(matchCountry) ? null : matchCountry.Trim(),
            string.IsNullOrWhiteSpace(matchCity) ? null : matchCity.Trim(),
            string.IsNullOrWhiteSpace(matchCompanyContains) ? null : matchCompanyContains.Trim(),
            defaultOwnerUserId is { } o && o != Guid.Empty ? o : null);
    }

    public void Deactivate() => IsActive = false;

    public bool Matches(string? country, string? city, string? company)
    {
        if (!IsActive) return false;

        if (MatchCountry is not null)
        {
            if (string.IsNullOrWhiteSpace(country) ||
                !string.Equals(country.Trim(), MatchCountry, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (MatchCity is not null)
        {
            if (string.IsNullOrWhiteSpace(city) ||
                !string.Equals(city.Trim(), MatchCity, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (MatchCompanyContains is not null)
        {
            if (string.IsNullOrWhiteSpace(company) ||
                !company.Contains(MatchCompanyContains, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }
}

public sealed record TerritoryAssignmentRuleId(Guid Value)
{
    public static TerritoryAssignmentRuleId New() => new(Guid.NewGuid());
}
