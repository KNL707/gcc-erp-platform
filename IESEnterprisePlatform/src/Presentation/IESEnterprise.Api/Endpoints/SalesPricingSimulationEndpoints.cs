using IESEnterprise.SalesManagement.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>SLS-05 — read-only pricing simulation for Quote Workspace.</summary>
public static class SalesPricingSimulationEndpoints
{
    public static void MapSalesPricingSimulationEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/pricing/simulate", async (
            [FromBody] SimulateQuoteLinePricingApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.ProductId == Guid.Empty || req.PriceBookId == Guid.Empty)
                return Results.BadRequest("productId and priceBookId are required.");
            if (req.Quantity <= 0)
                return Results.BadRequest("quantity must be greater than zero.");

            try
            {
                var dto = await mediator.Send(new SimulateQuoteLinePricingQuery(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.ProductId,
                    req.PriceBookId,
                    req.Quantity,
                    req.CurrencyCode,
                    req.AdditionalDiscountPercent,
                    req.VatRatePercent,
                    req.TaxJurisdiction,
                    req.IncludeSensitiveCommercials), ct);
                return Results.Ok(dto);
            }
            catch (Exception ex) when (ex.GetType().Name is "SalesDomainException")
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("SimulateQuoteLinePricing")
        .WithSummary("Read-only CPQ line pricing simulation (tax, margin floor, approver role).");
    }
}

public sealed record SimulateQuoteLinePricingApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductId,
    Guid PriceBookId,
    decimal Quantity,
    string? CurrencyCode = null,
    decimal? AdditionalDiscountPercent = null,
    decimal? VatRatePercent = null,
    string? TaxJurisdiction = null,
    bool IncludeSensitiveCommercials = false);
