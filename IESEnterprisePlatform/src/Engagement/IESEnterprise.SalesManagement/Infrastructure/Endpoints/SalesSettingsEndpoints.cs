using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace IESEnterprise.SalesManagement.Infrastructure.Endpoints;

/// <summary>CM-12 admin API — tenant settings, lookups, payment terms.</summary>
public static class SalesSettingsEndpoints
{
    public static IEndpointRouteBuilder MapSalesSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sales/settings").WithTags("SalesSettings");

        g.MapGet("/tenant", async (Guid tenantId, IMediator mediator, CancellationToken ct) =>
        {
            var dto = await mediator.Send(new GetSalesTenantSettingsQuery(tenantId), ct);
            return Results.Ok(dto);
        });

        g.MapPut("/tenant", async (UpsertSalesTenantSettingsRequest body, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new UpsertSalesTenantSettingsCommand(
                body.TenantId,
                body.DefaultCurrencyCode,
                body.DefaultPaymentTermId,
                body.DefaultPriceBookId,
                body.DefaultCreditClassCode,
                body.DefaultSalesChannelCode,
                body.DefaultRiskCategory,
                body.DefaultOverLimitTolerancePercent,
                body.DefaultVatTreatment,
                body.AllowPartialShipmentDefault,
                body.DefaultFreightTerms,
                body.DefaultIncoterm,
                body.CreditWarningPercent), ct);
            return Results.Ok(new { id });
        });

        g.MapPost("/lookups/seed", async (Guid tenantId, IMediator mediator, CancellationToken ct) =>
        {
            var n = await mediator.Send(new SeedSalesLookupsCommand(tenantId), ct);
            return Results.Ok(new { seeded = n });
        });

        g.MapGet("/lookups", async (Guid tenantId, string? category, IMediator mediator, CancellationToken ct) =>
        {
            var rows = await mediator.Send(new ListSalesLookupsQuery(tenantId, category), ct);
            return Results.Ok(rows);
        });

        g.MapPost("/lookups", async (CreateSalesLookupRequest body, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateSalesLookupCommand(
                body.TenantId, body.Category, body.Code, body.DisplayName, body.SortOrder), ct);
            return Results.Created($"/api/sales/settings/lookups/{id}", new { id });
        });

        g.MapGet("/payment-terms", async (Guid tenantId, bool? activeOnly, IMediator mediator, CancellationToken ct) =>
        {
            var rows = await mediator.Send(new ListPaymentTermsQuery(tenantId, activeOnly ?? false), ct);
            return Results.Ok(rows);
        });

        g.MapPost("/payment-terms", async (CreatePaymentTermRequest body, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreatePaymentTermCommand(
                body.TenantId, body.Code, body.Name, body.NetDays,
                body.EarlyPayDiscountPercent, body.EarlyPayDiscountDays), ct);
            return Results.Created($"/api/sales/settings/payment-terms/{id}", new { id });
        });

        return app;
    }
}

public sealed record UpsertSalesTenantSettingsRequest(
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
    decimal CreditWarningPercent = 80m);

public sealed record CreateSalesLookupRequest(
    Guid TenantId, string Category, string Code, string DisplayName, int SortOrder);

public sealed record CreatePaymentTermRequest(
    Guid TenantId, string Code, string Name, int NetDays,
    decimal? EarlyPayDiscountPercent, int? EarlyPayDiscountDays);
