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

        group.MapGet("/quotes/pending-approval", async (
           [FromQuery] Guid tenantId,
           [FromQuery] Guid businessUnitId,
           [FromQuery] string? requiredApproverRole,
           IMediator mediator,
           CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(
                new GetQuotesPendingApprovalQuery(tenantId, businessUnitId, requiredApproverRole), ct);
            return Results.Ok(result);
        });

        group.MapPost("/quotes", async (
            CreateQuoteApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateQuoteCommand(
                req.TenantId, req.BusinessUnitId, req.OpportunityId,
                req.ValidUntil, req.Notes,
                req.AccountId, req.ContactId, req.SalesRepUserId, req.PriceBookId), ct);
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
                req.Description, req.Quantity, req.UnitPrice,
                req.ProductId, req.PriceBookId), ct);
            return Results.Ok();
        });

        group.MapDelete("/quotes/{quoteId:guid}/lines/{lineId:guid}", async (
            Guid quoteId, Guid lineId, [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new RemoveQuoteLineCommand(tenantId, businessUnitId, quoteId, lineId), ct);
            return Results.Ok();
        });

        group.MapPut("/quotes/{quoteId:guid}/lines/{lineId:guid}/quantity", async (
            Guid quoteId, Guid lineId, UpdateQuoteLineQuantityApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new UpdateQuoteLineQuantityCommand(
                req.TenantId, req.BusinessUnitId, quoteId, lineId, req.Quantity), ct);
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

        group.MapPut("/quotes/{quoteId:guid}/header", async (
             Guid quoteId,
             UpdateQuoteHeaderApiRequest req,
             IMediator mediator,
             CancellationToken ct) =>
        {
            await mediator.Send(new UpdateQuoteHeaderCommand(
                req.TenantId, req.BusinessUnitId, quoteId,
                req.AccountId, req.ContactId, req.SalesRepUserId,
                req.AdditionalDiscountPercent, req.MarkupPercent), ct);
            return Results.Ok();
        });

        group.MapPut("/quotes/{quoteId:guid}/notes", async (
            Guid quoteId,
            UpdateQuoteNotesApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new UpdateQuoteNotesCommand(
                req.TenantId, req.BusinessUnitId, quoteId, req.Notes), ct);
            return Results.Ok();
        });

        group.MapPut("/quotes/{quoteId:guid}/price-book", async (
            Guid quoteId, SetQuotePriceBookApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new SetQuotePriceBookCommand(
                req.TenantId, req.BusinessUnitId, quoteId, req.PriceBookId), ct);
            return Results.Ok();
        });

        group.MapPost("/quotes/{quoteId:guid}/clone", async (
            Guid quoteId,
            CloneQuoteApiRequest req,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actorName = http.User.Claims
                .FirstOrDefault(c => c.Type == "name")?.Value ?? "Unknown";
            var actorEmail = http.User.Claims
                .FirstOrDefault(c => c.Type == "email")?.Value ?? string.Empty;
            var actorIdRaw = http.User.Claims
                .FirstOrDefault(c => c.Type == "sub")?.Value;
            var actorId = Guid.TryParse(actorIdRaw, out var g) ? g : Guid.Empty;

            var newQuoteId = await mediator.Send(new CloneQuoteCommand(
                req.TenantId, req.BusinessUnitId, quoteId,
                actorId, actorName, actorEmail, req.NewQuoteNumber), ct);
            return Results.Ok(newQuoteId);
        });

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

        group.MapGet("/quotes/{quoteId:guid}", async (
            Guid quoteId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var result = await mediator.Send(new GetQuoteDetailQuery(tenantId, quoteId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        group.MapPost("/quotes/{quoteId:guid}/bundles", async (
            Guid quoteId,
            AddBundleToQuoteApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new AddBundleToQuoteCommand(
                req.TenantId, req.BusinessUnitId, quoteId,
                req.ProductBundleId, req.PriceBookId, req.Quantity,
                req.SelectedOptionalComponentIds, req.GroupName), ct);
            return Results.Ok();
        });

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

        // ── Products (partial restore - full routes continue from main via local artifact) ──
        // Full product/price-book/territory/method routes + all request records are in
        // artifacts/SalesEndpoints.RESTORED.cs — completing via follow-up push of remainder.

        app.MapSalesQuoteLifecycleEndpoints();
    }
}
