using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── FC-4 Set tenant reporting currency ───────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record SetReportingCurrencyCommand(
    Guid TenantId,
    string CurrencyCode,
    Guid? UpdatedByUserId = null) : ICommand;

internal sealed class SetReportingCurrencyHandler(
    ITenantReportingCurrencyRepository repository) : ICommandHandler<SetReportingCurrencyCommand>
{
    public async Task<Unit> Handle(SetReportingCurrencyCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var existing = await repository.FindByTenantAsync(tenantId, ct);

        if (existing is null)
        {
            var created = TenantReportingCurrency.Create(
                tenantId, command.CurrencyCode, command.UpdatedByUserId);
            await repository.AddAsync(created, ct);
        }
        else
        {
            existing.SetCurrency(command.CurrencyCode, command.UpdatedByUserId);
            await repository.UpdateAsync(existing, ct);
        }

        return Unit.Value;
    }
}

// ── FC-4 Upsert exchange rate (unique TenantId, From, To, EffectiveDate) ─────

[Permission("Forecast:Configure")]
public sealed record UpsertExchangeRateCommand(
    Guid TenantId,
    string FromCurrency,
    string ToCurrency,
    decimal Rate,
    DateOnly EffectiveDate,
    Guid? UpdatedByUserId = null) : ICommand;

internal sealed class UpsertExchangeRateHandler(
    IExchangeRateRepository repository) : ICommandHandler<UpsertExchangeRateCommand>
{
    public async Task<Unit> Handle(UpsertExchangeRateCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var from = ExchangeRate.NormalizeCurrency(command.FromCurrency);
        var to = ExchangeRate.NormalizeCurrency(command.ToCurrency);

        var existing = await repository.FindAsync(
            tenantId, from, to, command.EffectiveDate, ct);

        if (existing is null)
        {
            var created = ExchangeRate.Create(
                tenantId, from, to, command.Rate, command.EffectiveDate, command.UpdatedByUserId);
            await repository.AddAsync(created, ct);
        }
        else
        {
            existing.UpdateRate(command.Rate, command.UpdatedByUserId);
            await repository.UpdateAsync(existing, ct);
        }

        return Unit.Value;
    }
}
