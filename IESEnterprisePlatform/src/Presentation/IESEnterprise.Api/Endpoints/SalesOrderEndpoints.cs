using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>SLS-07 / SLS-11 — SalesOrder create (quote or standalone) / confirm / cancel / list / get.</summary>
public static class SalesOrderEndpoints
{
    public static void MapSalesOrderEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/sales")
            .WithTags("Sales")
            .AllowAnonymous();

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
        .WithName("ListSalesOrders");

        // Standalone create (no quote)
        group.MapPost("/orders", async (
            [FromBody] CreateSalesOrderApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.Lines is null || req.Lines.Count == 0)
                return Results.BadRequest("At least one line is required.");

            try
            {
                var id = await mediator.Send(new CreateSalesOrderCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.OrderNumber,
                    req.AccountId,
                    req.ContactId,
                    req.OpportunityId,
                    req.SalesRepUserId,
                    req.BaseCurrencyCode,
                    req.BuyerTaxRegistrationNumber,
                    req.Lines.Select(l => new CreateSalesOrderLineRequest(
                        l.Description, l.Quantity, l.UnitPrice, l.ProductId, l.TaxAmount)).ToList()), ct);
                return Results.Ok(new { salesOrderId = id });
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest,
                    title: "Create SalesOrder failed");
            }
        })
        .WithName("CreateSalesOrder")
        .WithSummary("Create Draft SalesOrder without a source quote.");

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
        .WithName("CreateSalesOrderFromQuote");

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

        group.MapPut("/orders/{salesOrderId:guid}/assign-contract", async (
            Guid salesOrderId,
            [FromBody] AssignSalesContractApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new AssignSalesContractCommand(
                    req.TenantId, req.BusinessUnitId, salesOrderId, req.SalesContractId), ct);
                return Results.Ok();
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 400, title: "Assign contract failed");
            }
        }).WithName("AssignSalesContractToOrder");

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

public sealed record CreateSalesOrderApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string? OrderNumber,
    Guid? AccountId,
    Guid? ContactId,
    Guid? OpportunityId,
    Guid? SalesRepUserId,
    string? BaseCurrencyCode,
    string? BuyerTaxRegistrationNumber,
    IReadOnlyList<CreateSalesOrderLineApiRequest> Lines);

public sealed record CreateSalesOrderLineApiRequest(
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId = null,
    decimal? TaxAmount = null);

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
public sealed record AssignSalesContractApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid SalesContractId);