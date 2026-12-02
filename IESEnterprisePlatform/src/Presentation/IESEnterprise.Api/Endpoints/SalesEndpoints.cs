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


        // ── ADD new route for header updates ──────────────────────────────────────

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
        // ActorUserId/ActorDisplayName/ActorEmail sourced from JWT claims —
        // same pattern as the /approve endpoint above, never trusted from
        // the request body.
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

        // ── Products ──────────────────────────────────────────────────────────

        group.MapGet("/products", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new ListProductsQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        group.MapPost("/products", async (
            CreateProductApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.ActorUserId == Guid.Empty)
                return Results.BadRequest("actorUserId is required.");

            var id = await mediator.Send(new CreateProductCommand(
                TenantId: req.TenantId, BusinessUnitId: req.BusinessUnitId,
                Name: req.Name, CurrencyCode: req.CurrencyCode,
                ActorUserId: req.ActorUserId, ActorDisplayName: req.ActorDisplayName,
                ActorEmail: req.ActorEmail,
                ProductCode: req.ProductCode, ProductFamilyId: req.ProductFamilyId,
                PricingMethod: req.PricingMethod, IsOptional: req.IsOptional,
                IsTaxable: req.IsTaxable, UnitOfMeasure: req.UnitOfMeasure,
                WarrantyMonths: req.WarrantyMonths, ProductCategoryId: req.ProductCategoryId), ct);
            return Results.Ok(id);
        });

        group.MapPut("/products/{productId:guid}", async (
            Guid productId,
            UpdateProductApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.ActorUserId == Guid.Empty)
                return Results.BadRequest("actorUserId is required.");

            await mediator.Send(new UpdateProductCommand(
                TenantId: req.TenantId, BusinessUnitId: req.BusinessUnitId,
                ProductId: productId, Name: req.Name, CurrencyCode: req.CurrencyCode,
                UnitOfMeasure: req.UnitOfMeasure,
                ActorUserId: req.ActorUserId, ActorDisplayName: req.ActorDisplayName,
                ActorEmail: req.ActorEmail,
                ProductCode: req.ProductCode, ProductFamilyId: req.ProductFamilyId,
                WarrantyMonths: req.WarrantyMonths, PricingMethod: req.PricingMethod,
                DefaultQuantity: req.DefaultQuantity, ProductCategoryId: req.ProductCategoryId), ct);
            return Results.Ok();
        });

        group.MapPost("/products/{productId:guid}/clone", async (
            Guid productId,
            CloneProductApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.ActorUserId == Guid.Empty)
                return Results.BadRequest("actorUserId is required.");

            var id = await mediator.Send(new CloneProductCommand(
                TenantId: req.TenantId, BusinessUnitId: req.BusinessUnitId,
                SourceProductId: productId,
                ActorUserId: req.ActorUserId, ActorDisplayName: req.ActorDisplayName,
                ActorEmail: req.ActorEmail, NewName: req.NewName), ct);
            return Results.Ok(id);
        });

        group.MapGet("/products/{productId:guid}", async (
            Guid productId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var result = await mediator.Send(new GetProductDetailQuery(tenantId, productId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        group.MapPost("/products/{productId:guid}/bundle", async (
            Guid productId,
            CreateProductBundleApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.ActorUserId == Guid.Empty)
                return Results.BadRequest("actorUserId is required.");

            var id = await mediator.Send(new CreateProductBundleCommand(
                TenantId: req.TenantId, BusinessUnitId: req.BusinessUnitId,
                ParentProductId: productId, Name: req.Name,
                ActorUserId: req.ActorUserId, ActorDisplayName: req.ActorDisplayName,
                ActorEmail: req.ActorEmail,
                Components: req.Components, RollUpPricingBehavior: req.RollUpPricingBehavior), ct);
            return Results.Ok(id);
        });

        group.MapPut("/products/bundle/components/{componentId:guid}", async (
            Guid componentId,
            UpdateBundleComponentApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.ActorUserId == Guid.Empty)
                return Results.BadRequest("actorUserId is required.");

            var result = await mediator.Send(new UpdateBundleComponentCommand(
                req.TenantId, req.BusinessUnitId, componentId,
                req.ActorUserId, req.ActorDisplayName, req.ActorEmail,
                req.DefaultQuantity, req.MinQuantity, req.MaxQuantity,
                req.IsRequired, req.IsPriceRolledUp), ct);
            return Results.Ok(result);
        });

        // NOTE: truncated body below will be completed in follow-up if needed —
        // using full main file content via second push if incomplete.
        app.MapSalesQuoteLifecycleEndpoints();
    }
}
