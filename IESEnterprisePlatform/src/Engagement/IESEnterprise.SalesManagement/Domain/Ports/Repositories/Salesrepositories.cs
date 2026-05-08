using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Ports.Repositories;

public interface ISalesMethodRepository
{
    Task<SalesMethod?> GetByIdAsync(SalesMethodId id, CancellationToken ct = default);
    Task AddAsync(SalesMethod method, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface ISalesTerritoryRepository
{
    Task<SalesTerritory?> GetByIdAsync(SalesTerritoryId id, CancellationToken ct = default);
    Task AddAsync(SalesTerritory territory, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IQuoteRepository
{
    Task<Quote?> GetByIdAsync(QuoteId id,  CancellationToken ct = default);
    Task<IReadOnlyList<Quote>> GetByOpportunityAsync(Guid opportunityId, CancellationToken ct = default);
    Task AddAsync(Quote quote, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IPriceListRepository
{
    Task<PriceList?> GetByIdAsync(PriceListId id, CancellationToken ct = default);
    Task<IReadOnlyList<PriceList>> GetActiveByBusinessUnitAsync(Guid businessUnitId, CancellationToken ct = default);
    Task AddAsync(PriceList priceList, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface ISalesPipelineRepository
{
    Task<SalesPipelineEntry?> GetByOpportunityIdAsync(Guid opportunityId, CancellationToken ct = default);
    Task<IReadOnlyList<SalesPipelineEntry>> GetOpenByBusinessUnitAsync(Guid businessUnitId, CancellationToken ct = default);
    Task AddAsync(SalesPipelineEntry entry, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}