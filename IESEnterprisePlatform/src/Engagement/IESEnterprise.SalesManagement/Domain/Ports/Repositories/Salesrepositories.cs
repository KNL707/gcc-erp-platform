using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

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
}

public interface IPriceListRepository
{
    Task<PriceList?> FindByIdAsync(PriceListId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<PriceList>> FindActiveByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(PriceList priceList, CancellationToken ct = default);
    Task UpdateAsync(PriceList priceList, CancellationToken ct = default);
}

public interface ISalesPipelineRepository
{
    Task<SalesPipelineEntry?> FindByOpportunityIdAsync(Guid opportunityId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<SalesPipelineEntry>> FindOpenByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(SalesPipelineEntry entry, CancellationToken ct = default);
    Task UpdateAsync(SalesPipelineEntry entry, CancellationToken ct = default);
}