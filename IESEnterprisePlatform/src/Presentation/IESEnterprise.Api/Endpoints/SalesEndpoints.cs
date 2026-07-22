using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class SalesEndpoints
{
    public static void MapSalesEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/sales")
            .WithTags("Sales")
            .AllowAnonymous(); // Phase 1 — rule 5.13

        // ── Pipeline ──────────────────────────────────────────────────────────

        group.MapGet("/pipeline", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new GetPipelineQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        // ── Forecast ──────────────────────────────────────────────────────────

        group.MapGet("/forecast", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new GetForecastQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        // ── Quotes ────────────────────────────────────────────────────────────

        group.MapGet("/quotes", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            [FromQuery] Guid? opportunityId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(
                new ListQuotesByBusinessUnitQuery(tenantId, businessUnitId, opportunityId), ct);
            return Results.Ok(result);
        });

        group.MapPost("/quotes", async (
            CreateQuoteApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateQuoteCommand(
                req.TenantId, req.BusinessUnitId, req.OpportunityId,
                req.QuoteNumber, req.ValidUntil, req.Notes), ct);
            return Results.Ok(id);
        });

        group.MapPost("/quotes/{quoteId:guid}/lines", async (
            Guid quoteId,
            AddQuoteLineApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new AddQuoteLineCommand(
                req.TenantId, req.BusinessUnitId, quoteId,
                req.Description, req.Quantity, req.UnitPrice), ct);
            return Results.Ok();
        });

        group.MapPut("/quotes/{quoteId:guid}/issue", async (
            Guid quoteId,
            IssueQuoteApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new IssueQuoteCommand(
                req.TenantId, req.BusinessUnitId, quoteId), ct);
            return Results.Ok();
        });

        // ApproverRole, ApproverId, ApproverName all sourced from JWT — never from request body.
        // This ensures the audit record reflects the authenticated identity, not a self-declared value.
        group.MapPut("/quotes/{quoteId:guid}/approve", async (
            Guid quoteId,
            ApproveQuoteApiRequest req,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var approverRole = http.User.Claims
                .FirstOrDefault(c => c.Type == "role")?.Value ?? string.Empty;

            var approverName = http.User.Claims
                .FirstOrDefault(c => c.Type == "name")?.Value ?? "Unknown";

            var approverIdRaw = http.User.Claims
                .FirstOrDefault(c => c.Type == "sub")?.Value;
            var approverId = Guid.TryParse(approverIdRaw, out var g) ? g : Guid.Empty;

            try
            {
                await mediator.Send(new ApproveQuoteCommand(
                    req.TenantId, req.BusinessUnitId, quoteId,
                    approverId, approverName, approverRole), ct);
                return Results.Ok();
            }
            catch (IESEnterprise.SalesManagement.Domain.Exceptions.SalesDomainException ex)
            {
                return Results.Problem(
                    detail: ex.Message,
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Insufficient discount approval authority");
            }
        });

        // ── Pipeline stage update (Task 3.3 write action) ─────────────────────

        group.MapPut("/pipeline/{opportunityId:guid}/stage", async (
            Guid opportunityId,
            UpdatePipelineStageApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new UpdatePipelineStageCommand(
                req.TenantId, req.BusinessUnitId, opportunityId,
                req.StageName, req.ProbabilityPercent, req.EstimatedValue), ct);
            return Results.Ok();
        });

        // ── Price Books ───────────────────────────────────────────────────────

        group.MapGet("/price-books", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new ListPriceBooksQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        group.MapPost("/price-books", async (
            CreatePriceBookApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreatePriceBookCommand(
                req.TenantId, req.Name, req.EffectiveFrom,
                req.BusinessUnitId, req.EffectiveTo), ct);
            return Results.Ok(id);
        });

        group.MapPost("/price-books/{priceBookId:guid}/entries", async (
            Guid priceBookId,
            AddPriceBookEntryApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new AddPriceBookEntryCommand(
                req.TenantId, priceBookId, req.ProductId,
                req.UnitPrice, req.CurrencyCode), ct);
            return Results.Ok(id);
        });

        // ── Sales Methods ─────────────────────────────────────────────────────

        group.MapGet("/methods", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new ListSalesMethodsQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        group.MapPost("/methods", async (
            CreateSalesMethodApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateSalesMethodCommand(
                req.TenantId, req.BusinessUnitId, req.Name, req.Description), ct);
            return Results.Ok(id);
        });

        // ── Territories ───────────────────────────────────────────────────────

        group.MapGet("/territories", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new ListTerritoriesQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        group.MapPost("/territories", async (
            CreateSalesTerritoryApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateSalesTerritoryCommand(
                req.TenantId, req.BusinessUnitId, req.Name, req.TerritoryType, req.Scope), ct);
            return Results.Ok(id);
        });

        group.MapPost("/territories/{territoryId:guid}/representatives", async (
            Guid territoryId,
            AssignRepApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new AssignRepresentativeCommand(
                req.TenantId, req.BusinessUnitId, territoryId,
                req.UserId, req.FullName, req.Email), ct);
            return Results.Ok();
        });
    }
}

// ── Request records ───────────────────────────────────────────────────────────

public sealed record CreateQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string QuoteNumber,
    DateOnly ValidUntil,
    string? Notes = null);

public sealed record AddQuoteLineApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Description,
    int Quantity,
    decimal UnitPrice);

public sealed record IssueQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record ApproveQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);  // ApproverRole/Id/Name sourced from JWT claims in endpoint

public sealed record UpdatePipelineStageApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string StageName,
    decimal ProbabilityPercent,
    decimal EstimatedValue);

public sealed record CreatePriceBookApiRequest(
    Guid TenantId,
    string Name,
    DateOnly EffectiveFrom,
    Guid? BusinessUnitId = null,
    DateOnly? EffectiveTo = null);

public sealed record AddPriceBookEntryApiRequest(
    Guid TenantId,
    Guid ProductId,
    decimal UnitPrice,
    string CurrencyCode);

public sealed record CreateSalesMethodApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string? Description = null);

public sealed record CreateSalesTerritoryApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string TerritoryType,
    string? Scope = null);

public sealed record AssignRepApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid UserId,
    string FullName,
    string? Email = null);