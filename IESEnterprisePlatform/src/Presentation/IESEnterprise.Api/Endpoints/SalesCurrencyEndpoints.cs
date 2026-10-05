using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// FC-4 — reporting currency + exchange rates API.
/// Call MapSalesCurrencyEndpoints from Program.cs after MapSalesEndpoints
/// (and after MapSalesStageProbabilityEndpoints if present).
/// </summary>
public static class SalesCurrencyEndpoints
{
    public static IEndpointRouteBuilder MapSalesCurrencyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sales")
            .WithTags("Sales")
            .AllowAnonymous(); // Phase 1 — same as MapSalesEndpoints

        // GET /api/sales/reporting-currency?tenantId=
        group.MapGet("/reporting-currency", async (
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(new GetReportingCurrencyQuery(tenantId), ct);
            return Results.Ok(result);
        }).WithName("GetReportingCurrency");

        // PUT /api/sales/reporting-currency
        group.MapPut("/reporting-currency", async (
            [FromBody] SetReportingCurrencyApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            if (string.IsNullOrWhiteSpace(req.CurrencyCode))
                return Results.BadRequest(new { errors = new[] { "currencyCode is required." } });

            try
            {
                await mediator.Send(new SetReportingCurrencyCommand(
                    req.TenantId, req.CurrencyCode, req.UpdatedByUserId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("SetReportingCurrency");

        // GET /api/sales/exchange-rates?tenantId=
        group.MapGet("/exchange-rates", async (
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(new ListExchangeRatesQuery(tenantId), ct);
            return Results.Ok(result);
        }).WithName("ListExchangeRates");

        // PUT /api/sales/exchange-rates
        group.MapPut("/exchange-rates", async (
            [FromBody] UpsertExchangeRateApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            if (string.IsNullOrWhiteSpace(req.FromCurrency) || string.IsNullOrWhiteSpace(req.ToCurrency))
                return Results.BadRequest(new { errors = new[] { "fromCurrency and toCurrency are required." } });

            try
            {
                await mediator.Send(new UpsertExchangeRateCommand(
                    req.TenantId,
                    req.FromCurrency,
                    req.ToCurrency,
                    req.Rate,
                    req.EffectiveDate,
                    req.UpdatedByUserId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("UpsertExchangeRate");

        return app;
    }
}

public sealed record SetReportingCurrencyApiRequest(
    Guid TenantId,
    string CurrencyCode,
    Guid? UpdatedByUserId = null);

public sealed record UpsertExchangeRateApiRequest(
    Guid TenantId,
    string FromCurrency,
    string ToCurrency,
    decimal Rate,
    DateOnly EffectiveDate,
    Guid? UpdatedByUserId = null);
