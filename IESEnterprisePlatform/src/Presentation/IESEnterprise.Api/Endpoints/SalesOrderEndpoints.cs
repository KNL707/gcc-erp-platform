using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>SLS-07 / SLS-11 — SalesOrder create / confirm / cancel / list / get.</summary>
public static class SalesOrderEndpoints
{
    public static void MapSalesOrderEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/sales")
            .WithTags("Sales")
            .AllowAnonymous(); // Phase 1 — matches MapSalesEndpoints

        group.MapGet("/orders", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var items = await mediator.Send(
                new ListSalesOrdersByBusinessUnitQuery(tenantId, businessUnitId), ct);
            return Results.Ok(items);
        })
        .WithName("ListSalesOrders")
        .WithSummary("List SalesOrders for a business unit (SLS-11 raw SQL projection).");

        group.MapPost("/orders/from-quote", async (
            [FromBody] CreateSalesOrderFromQuoteApiRequest req,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.QuoteId == Guid.Empty)
                return Results.BadRequest("quoteId is required.");

            var (actorId, actorName) = ResolveActor(http);

            try
            {
                await mediator.Send(new CreateSalesOrderFromAcceptedQuoteCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.QuoteId,
                    req.OrderNumber,
                    req.BuyerTaxRegistrationNumber,
                    actorId,
                    actorName), ct);
                return Results.Ok();
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest,
                    title: "Create SalesOrder failed");
            }
        })
        .WithName("CreateSalesOrderFromQuote")
        .WithSummary("Create Draft SalesOrder from an Accepted Quote. OrderNumber optional (allocator).")
        ;

        group.MapPut("/orders/{salesOrderId:guid}/confirm", async (
            Guid salesOrderId,
            [FromBody] SalesOrderActionApiRequest req,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var (actorId, actorName) = ResolveActor(http);
            try
            {
                await mediator.Send(new ConfirmSalesOrderCommand(
                    req.TenantId, req.BusinessUnitId, salesOrderId, actorId, actorName), ct);
                return Results.Ok();
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest,
                    title: "Confirm SalesOrder failed");
            }
        })
        .WithName("ConfirmSalesOrder");

        group.MapPut("/orders/{salesOrderId:guid}/cancel", async (
            Guid salesOrderId,
            [FromBody] CancelSalesOrderApiRequest req,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Reason))
                return Results.BadRequest("reason is required.");

            var (actorId, actorName) = ResolveActor(http);
            try
            {
                await mediator.Send(new CancelSalesOrderCommand(
                    req.TenantId, req.BusinessUnitId, salesOrderId, req.Reason.Trim(), actorId, actorName), ct);
                return Results.Ok();
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest,
                    title: "Cancel SalesOrder failed");
            }
        })
        .WithName("CancelSalesOrder");

        group.MapGet("/orders/{salesOrderId:guid}", async (
            Guid salesOrderId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var dto = await mediator.Send(new GetSalesOrderDetailQuery(tenantId, salesOrderId), ct);
            return dto is null ? Results.NotFound() : Results.Ok(dto);
        })
        .WithName("GetSalesOrderDetail");
    }

    private static (Guid ActorId, string ActorName) ResolveActor(HttpContext http)
    {
        var actorName = http.User.Claims.FirstOrDefault(c => c.Type == "name")?.Value ?? "Unknown";
        var actorIdRaw = http.User.Claims.FirstOrDefault(c => c.Type == "sub")?.Value;
        var actorId = Guid.TryParse(actorIdRaw, out var g) ? g : Guid.Empty;
        return (actorId, actorName);
    }
}

public sealed record CreateSalesOrderFromQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    string? OrderNumber = null,
    string? BuyerTaxRegistrationNumber = null);

public sealed record SalesOrderActionApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record CancelSalesOrderApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Reason);
