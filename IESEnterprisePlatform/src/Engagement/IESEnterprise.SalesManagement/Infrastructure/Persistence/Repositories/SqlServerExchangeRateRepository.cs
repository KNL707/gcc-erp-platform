using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerExchangeRateRepository(SalesDbContext db) : IExchangeRateRepository
{
    public async Task<ExchangeRate?> FindAsync(
        TenantId tenantId, string fromCurrency, string toCurrency, DateOnly effectiveDate, CancellationToken ct = default)
    {
        var tenantGuid = tenantId.Value;
        fromCurrency = ExchangeRate.NormalizeCurrency(fromCurrency);
        toCurrency = ExchangeRate.NormalizeCurrency(toCurrency);

        return await db.ExchangeRates
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && x.FromCurrency == fromCurrency
                        && x.ToCurrency == toCurrency
                        && x.EffectiveDate == effectiveDate)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<ExchangeRate>> ListAsync(TenantId tenantId, CancellationToken ct = default)
    {
        var tenantGuid = tenantId.Value;
        return await db.ExchangeRates
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId)
            .OrderByDescending(x => x.EffectiveDate)
            .ThenBy(x => x.FromCurrency)
            .ThenBy(x => x.ToCurrency)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ExchangeRateSnapshot>> ListSnapshotsAsOfAsync(
        TenantId tenantId, DateOnly asOf, CancellationToken ct = default)
    {
        var tenantGuid = tenantId.Value;
        var rows = await db.ExchangeRates
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && x.EffectiveDate <= asOf)
            .Select(x => new ExchangeRateSnapshot(x.FromCurrency, x.ToCurrency, x.Rate, x.EffectiveDate))
            .ToListAsync(ct);
        return rows;
    }

    public async Task AddAsync(ExchangeRate rate, CancellationToken ct = default)
    {
        db.ExchangeRates.Add(rate);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ExchangeRate rate, CancellationToken ct = default)
    {
        db.ExchangeRates.Update(rate);
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class SqlServerTenantReportingCurrencyRepository(SalesDbContext db)
    : ITenantReportingCurrencyRepository
{
    public async Task<TenantReportingCurrency?> FindByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        var tenantGuid = tenantId.Value;
        return await db.TenantReportingCurrencies
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task AddAsync(TenantReportingCurrency entity, CancellationToken ct = default)
    {
        db.TenantReportingCurrencies.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(TenantReportingCurrency entity, CancellationToken ct = default)
    {
        db.TenantReportingCurrencies.Update(entity);
        await db.SaveChangesAsync(ct);
    }
}
