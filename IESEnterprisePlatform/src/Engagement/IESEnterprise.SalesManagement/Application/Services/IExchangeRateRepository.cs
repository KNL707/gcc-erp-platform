using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;

namespace IESEnterprise.SalesManagement.Application.Services;

public interface IExchangeRateRepository
{
    Task<ExchangeRate?> FindAsync(
        TenantId tenantId, string fromCurrency, string toCurrency, DateOnly effectiveDate, CancellationToken ct = default);

    Task<IReadOnlyList<ExchangeRate>> ListAsync(TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<ExchangeRateSnapshot>> ListSnapshotsAsOfAsync(
        TenantId tenantId, DateOnly asOf, CancellationToken ct = default);

    Task AddAsync(ExchangeRate rate, CancellationToken ct = default);
    Task UpdateAsync(ExchangeRate rate, CancellationToken ct = default);
}

public interface ITenantReportingCurrencyRepository
{
    Task<TenantReportingCurrency?> FindByTenantAsync(TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(TenantReportingCurrency entity, CancellationToken ct = default);
    Task UpdateAsync(TenantReportingCurrency entity, CancellationToken ct = default);
}
