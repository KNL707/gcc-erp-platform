using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Queries;

// ── FC-4 DTOs ────────────────────────────────────────────────────────────────

public sealed record ReportingCurrencyDto(string? CurrencyCode, DateTimeOffset? UpdatedAt);

public sealed record ExchangeRateDto(
    Guid Id,
    string FromCurrency,
    string ToCurrency,
    decimal Rate,
    DateOnly EffectiveDate,
    DateTimeOffset UpdatedAt);

// ── FC-4 Get reporting currency ──────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record GetReportingCurrencyQuery(Guid TenantId) : IQuery<ReportingCurrencyDto>;

internal sealed class GetReportingCurrencyQueryHandler(
    ITenantReportingCurrencyRepository repository)
    : IRequestHandler<GetReportingCurrencyQuery, ReportingCurrencyDto>
{
    public async Task<ReportingCurrencyDto> Handle(
        GetReportingCurrencyQuery query, CancellationToken ct)
    {
        var entity = await repository.FindByTenantAsync(new TenantId(query.TenantId), ct);
        return entity is null
            ? new ReportingCurrencyDto(null, null)
            : new ReportingCurrencyDto(entity.CurrencyCode, entity.UpdatedAt);
    }
}

// ── FC-4 List exchange rates ─────────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record ListExchangeRatesQuery(Guid TenantId) : IQuery<IReadOnlyList<ExchangeRateDto>>;

internal sealed class ListExchangeRatesQueryHandler(
    IExchangeRateRepository repository)
    : IRequestHandler<ListExchangeRatesQuery, IReadOnlyList<ExchangeRateDto>>
{
    public async Task<IReadOnlyList<ExchangeRateDto>> Handle(
        ListExchangeRatesQuery query, CancellationToken ct)
    {
        var rows = await repository.ListAsync(new TenantId(query.TenantId), ct);
        return rows
            .Select(r => new ExchangeRateDto(
                r.Id.Value,
                r.FromCurrency,
                r.ToCurrency,
                r.Rate,
                r.EffectiveDate,
                r.UpdatedAt))
            .ToList()
            .AsReadOnly();
    }
}
