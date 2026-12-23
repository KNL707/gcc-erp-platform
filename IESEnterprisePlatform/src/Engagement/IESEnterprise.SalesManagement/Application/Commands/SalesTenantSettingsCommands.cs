using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

[Permission("SalesSettings:Manage")]
public sealed record GetSalesTenantSettingsQuery(Guid TenantId) : IRequest<SalesTenantSettingsDto>;

/// <summary>Wire DTO — enum fields as strings so Blazor System.Text.Json does not fail on numeric enums.</summary>
public sealed record SalesTenantSettingsDto(
    Guid Id,
    Guid TenantId,
    string DefaultCurrencyCode,
    Guid? DefaultPaymentTermId,
    Guid? DefaultPriceBookId,
    string? DefaultCreditClassCode,
    string? DefaultSalesChannelCode,
    string DefaultRiskCategory,
    decimal? DefaultOverLimitTolerancePercent,
    string DefaultVatTreatment,
    bool AllowPartialShipmentDefault,
    string? DefaultFreightTerms,
    string? DefaultIncoterm,
    decimal CreditWarningPercent);

[Permission("SalesSettings:Manage")]
public sealed record UpsertSalesTenantSettingsCommand(
    Guid TenantId,
    string DefaultCurrencyCode,
    Guid? DefaultPaymentTermId,
    Guid? DefaultPriceBookId,
    string? DefaultCreditClassCode,
    string? DefaultSalesChannelCode,
    RiskCategory DefaultRiskCategory,
    decimal? DefaultOverLimitTolerancePercent,
    VatTreatment DefaultVatTreatment,
    bool AllowPartialShipmentDefault,
    FreightTerms? DefaultFreightTerms,
    Incoterm2020? DefaultIncoterm,
    decimal CreditWarningPercent = 80m) : IRequest<Guid>;

public interface ISalesTenantSettingsRepository
{
    Task<SalesTenantSettings?> FindByTenantAsync(TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(SalesTenantSettings settings, CancellationToken ct = default);
    Task UpdateAsync(SalesTenantSettings settings, CancellationToken ct = default);
}

public sealed class GetSalesTenantSettingsHandler(ISalesTenantSettingsRepository repo)
    : IRequestHandler<GetSalesTenantSettingsQuery, SalesTenantSettingsDto>
{
    public async Task<SalesTenantSettingsDto> Handle(GetSalesTenantSettingsQuery request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var row = await repo.FindByTenantAsync(tenantId, ct)
            ?? SalesTenantSettings.CreateDefault(tenantId);

        return new SalesTenantSettingsDto(
            row.Id,
            row.TenantId.Value,
            row.DefaultCurrencyCode,
            row.DefaultPaymentTermId,
            row.DefaultPriceBookId,
            row.DefaultCreditClassCode,
            row.DefaultSalesChannelCode,
            row.DefaultRiskCategory.ToString(),
            row.DefaultOverLimitTolerancePercent,
            row.DefaultVatTreatment.ToString(),
            row.AllowPartialShipmentDefault,
            row.DefaultFreightTerms?.ToString(),
            row.DefaultIncoterm?.ToString(),
            row.CreditWarningPercent);
    }
}

public sealed class UpsertSalesTenantSettingsHandler(ISalesTenantSettingsRepository repo)
    : IRequestHandler<UpsertSalesTenantSettingsCommand, Guid>
{
    public async Task<Guid> Handle(UpsertSalesTenantSettingsCommand request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var existing = await repo.FindByTenantAsync(tenantId, ct);
        if (existing is null)
        {
            var created = SalesTenantSettings.CreateDefault(tenantId, request.DefaultCurrencyCode);
            created.Update(
                request.DefaultCurrencyCode, request.DefaultPaymentTermId, request.DefaultPriceBookId,
                request.DefaultCreditClassCode, request.DefaultSalesChannelCode,
                request.DefaultRiskCategory, request.DefaultOverLimitTolerancePercent,
                request.DefaultVatTreatment, request.AllowPartialShipmentDefault,
                request.DefaultFreightTerms, request.DefaultIncoterm, request.CreditWarningPercent);
            await repo.AddAsync(created, ct);
            return created.Id;
        }

        existing.Update(
            request.DefaultCurrencyCode, request.DefaultPaymentTermId, request.DefaultPriceBookId,
            request.DefaultCreditClassCode, request.DefaultSalesChannelCode,
            request.DefaultRiskCategory, request.DefaultOverLimitTolerancePercent,
            request.DefaultVatTreatment, request.AllowPartialShipmentDefault,
            request.DefaultFreightTerms, request.DefaultIncoterm, request.CreditWarningPercent);
        await repo.UpdateAsync(existing, ct);
        return existing.Id;
    }
}
