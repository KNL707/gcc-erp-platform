using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Domain.Ports.Repositories;


public interface ISalesMethodRepository
{
    Task<SalesMethod?> FindByIdAsync(SalesMethodId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<SalesMethod>> FindByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(SalesMethod method, CancellationToken ct = default);
    Task UpdateAsync(SalesMethod method, CancellationToken ct = default);
}

public interface ISalesTerritoryRepository
{
    Task<SalesTerritory?> FindByIdAsync(SalesTerritoryId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<SalesTerritory>> FindByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(SalesTerritory territory, CancellationToken ct = default);
    Task UpdateAsync(SalesTerritory territory, CancellationToken ct = default);
}

public interface IQuoteRepository
{
    Task<Quote?> FindByIdAsync(QuoteId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Quote>> FindByOpportunityAsync(Guid opportunityId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Quote>> FindByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(Quote quote, CancellationToken ct = default);
    Task UpdateAsync(Quote quote, CancellationToken ct = default);
    Task<Quote?> FindByPublicAccessTokenAsync(string token, CancellationToken ct = default);
}

public interface IPriceBookRepository
{
    Task<PriceBook?> FindByIdAsync(
        PriceBookId id, TenantId tenantId, CancellationToken ct = default);

    /// <summary>
    /// Returns active PriceBooks visible to the given BU: tenant-wide books
    /// (BusinessUnitId == null) PLUS books restricted to this specific BU.
    /// </summary>
    Task<IReadOnlyList<PriceBook>> FindActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(PriceBook priceBook, CancellationToken ct = default);
    Task UpdateAsync(PriceBook priceBook, CancellationToken ct = default);
}

public interface ISalesPipelineRepository
{
    Task<SalesPipelineEntry?> FindByOpportunityIdAsync(Guid opportunityId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<SalesPipelineEntry>> FindOpenByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(SalesPipelineEntry entry, CancellationToken ct = default);
    Task UpdateAsync(SalesPipelineEntry entry, CancellationToken ct = default);
}

// ── PriceBook ─────────────────────────────────────────────────────────────────

public interface IPriceRuleRepository
{
    Task<PriceRule?> FindByIdAsync(
        PriceRuleId id, TenantId tenantId, CancellationToken ct = default);

    /// <summary>
    /// Active rules visible to the given BU (tenant-wide + BU-specific),
    /// ordered by Priority descending — highest-priority rule evaluated
    /// first. PricingEngine integration takes the FIRST match from this
    /// ordering (rules do not stack — see PriceRule.cs).
    /// </summary>
    Task<IReadOnlyList<PriceRule>> FindActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(PriceRule rule, CancellationToken ct = default);
    Task UpdateAsync(PriceRule rule, CancellationToken ct = default);
}

public interface IDiscountScheduleRepository
{
    Task<DiscountSchedule?> FindByIdAsync(
        DiscountScheduleId id, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<DiscountSchedule>> FindActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(DiscountSchedule schedule, CancellationToken ct = default);
    Task UpdateAsync(DiscountSchedule schedule, CancellationToken ct = default);
}

