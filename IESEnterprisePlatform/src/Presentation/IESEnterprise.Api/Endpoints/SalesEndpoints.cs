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
            .AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>(); // Phase 1 — rule 5.13

        group.MapSalesPricingSimulationEndpoints();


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
            // P1-08: use the HIGHEST recognised approver role across all role claims (not just the first),
            // and an empty string when none qualifies so the handler fails closed.
            var approverRole = ApproverRoleResolver.ResolveFromPrincipal(http.User);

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

        //group.MapPost("/products/{productId:guid}/bundle/components", async (
        //    Guid productId,
        //    AddBundleComponentApiRequest req,
        //    IMediator mediator,
        //    CancellationToken ct) =>
        //{
        //    if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
        //        return Results.BadRequest("tenantId and businessUnitId are required.");
        //    if (req.ActorUserId == Guid.Empty)
        //        return Results.BadRequest("actorUserId is required.");

        //    var result = await mediator.Send(new AddBundleComponentCommand(
        //        req.TenantId, req.BusinessUnitId, productId,
        //        req.ActorUserId, req.ActorDisplayName, req.ActorEmail, req.Component), ct);
        //    return Results.Ok(result);
        //});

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

        group.MapDelete("/products/bundle/components/{componentId:guid}", async (
            Guid componentId,
            [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            [FromQuery] Guid actorUserId, [FromQuery] string actorDisplayName, [FromQuery] string actorEmail,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (actorUserId == Guid.Empty)
                return Results.BadRequest("actorUserId is required.");

            await mediator.Send(new RemoveBundleComponentCommand(
                tenantId, businessUnitId, componentId, actorUserId, actorDisplayName, actorEmail), ct);
            return Results.Ok();
        });

        group.MapPut("/products/bundle/components/{componentId:guid}/move", async (
            Guid componentId,
            MoveBundleComponentApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            await mediator.Send(new MoveBundleComponentCommand(
                req.TenantId, req.BusinessUnitId, componentId, req.Direction), ct);
            return Results.Ok();
        });

        group.MapGet("/products/{productId:guid}/price-books", async (
            Guid productId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(new GetPriceBooksForProductQuery(tenantId, productId), ct);
            return Results.Ok(result);
        });

        group.MapGet("/products/{productId:guid}/price-rules", async (
            Guid productId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(new GetPriceRulesForProductQuery(tenantId, productId), ct);
            return Results.Ok(result);
        });

        group.MapGet("/products/{productId:guid}/audit-entries", async (
            Guid productId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(
                new GetAuditEntriesForEntityQuery(tenantId, "Product", productId), ct);
            return Results.Ok(result);
        });

        group.MapPut("/products/{productId:guid}/activate", async (
            Guid productId,
            ProductLifecycleApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ActivateProductCommand(req.TenantId, req.BusinessUnitId, productId), ct);
            return Results.Ok();
        });

        group.MapPut("/products/{productId:guid}/deactivate", async (
            Guid productId,
            ProductLifecycleApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new DeactivateProductCommand(req.TenantId, req.BusinessUnitId, productId), ct);
            return Results.Ok();
        });

        // Tenant-wide product list — no BU filter. Used by PriceBooks.razor's
        // "Add Entry" picker for tenant-wide price books. Path is 2 segments
        // ("/products/by-tenant"), no collision with the 3-segment
        // "/products/{id}/activate" style routes above.
        group.MapGet("/products/by-tenant", async (
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var result = await mediator.Send(new ListProductsByTenantQuery(tenantId), ct);
            return Results.Ok(result);
        });

        // ── Product Families ─────────────────────────────────────────────────

        group.MapGet("/product-families", async (
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var result = await mediator.Send(new ListProductFamiliesQuery(tenantId), ct);
            return Results.Ok(result);
        });

        group.MapPost("/product-families", async (
            CreateProductFamilyApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateProductFamilyCommand(
                req.TenantId, req.Name, req.Description, req.SortOrder), ct);
            return Results.Ok(id);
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

        group.MapPut("/price-books/{priceBookId:guid}/entries/{entryId:guid}", async (
            Guid priceBookId,
            Guid entryId,
            UpdatePriceBookEntryApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            await mediator.Send(new UpdatePriceBookEntryCommand(
                req.TenantId, priceBookId, entryId, req.UnitPrice, req.CurrencyCode), ct);
            return Results.Ok();
        });

        group.MapGet("/price-books/{priceBookId:guid}/entries", async (
            Guid priceBookId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var result = await mediator.Send(new GetPriceBookEntriesQuery(tenantId, priceBookId), ct);
            return Results.Ok(result);
        });

        group.MapGet("/price-books/{priceBookId:guid}/products", async (
            Guid priceBookId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListProductsForPriceBookQuery(tenantId, priceBookId), ct);
            return Results.Ok(result);
        });

        // ── Price Rules ───────────────────────────────────────────────────────

        group.MapGet("/price-rules", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new ListPriceRulesQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        group.MapPost("/price-rules", async (
            CreatePriceRuleApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreatePriceRuleCommand(
                req.TenantId, req.Name, req.DiscountPercent, req.BusinessUnitId, req.Priority), ct);
            return Results.Ok(id);
        });

        group.MapPost("/price-rules/{priceRuleId:guid}/conditions", async (
            Guid priceRuleId,
            AddPriceRuleConditionApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new AddPriceRuleConditionCommand(
                req.TenantId, priceRuleId, req.FieldName, req.Operator, req.Value), ct);
            return Results.Ok(id);
        });

        // ── Discount Schedules ────────────────────────────────────────────────

        group.MapGet("/discount-schedules", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new ListDiscountSchedulesQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        group.MapPost("/discount-schedules", async (
            CreateDiscountScheduleApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateDiscountScheduleCommand(
                req.TenantId, req.Name, req.BusinessUnitId, req.EffectiveFrom, req.EffectiveTo), ct);
            return Results.Ok(id);
        });

        group.MapPost("/discount-schedules/{discountScheduleId:guid}/tiers", async (
            Guid discountScheduleId,
            AddDiscountScheduleTierApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new AddDiscountScheduleTierCommand(
                req.TenantId, discountScheduleId, req.MinQuantity, req.MaxQuantity, req.DiscountPercent), ct);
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

        app.MapSalesQuoteLifecycleEndpoints();

        // ── Customers ─────────────────────────────────────────────────────────

        group.MapGet("/customers", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(
                new ListCustomersByBusinessUnitQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        group.MapGet("/customers/{customerId:guid}", async (
            Guid customerId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var result = await mediator.Send(new GetCustomerDetailQuery(tenantId, customerId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        group.MapPost("/customers", async (
            [FromBody] CreateCustomerCommand command,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(command, ct);
            return Results.Created($"/api/sales/customers/{id}", new { id });
        });

        group.MapPut("/customers/{customerId:guid}", async (
            Guid customerId,
            [FromBody] UpdateCustomerCommand body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");
            await mediator.Send(body, ct);
            return Results.NoContent();
        });

        group.MapPost("/customers/{customerId:guid}/contacts", async (
            Guid customerId,
            [FromBody] AddCustomerContactCommand body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");
            var contactId = await mediator.Send(body, ct);
            return Results.Created($"/api/sales/customers/{customerId}/contacts/{contactId}", new { contactId });
        });

        group.MapPost("/customers/{customerId:guid}/contacts/{contactId:guid}/set-primary", async (
            Guid customerId,
            Guid contactId,
            [FromBody] SetPrimaryContactCommand body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (customerId != body.CustomerId || contactId != body.ContactId)
                return Results.BadRequest("Route ids must match body.");
            await mediator.Send(body, ct);
            return Results.NoContent();
        });

        group.MapPost("/customers/{customerId:guid}/addresses", async (
            Guid customerId,
            [FromBody] AddCustomerAddressCommand body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");
            var addressId = await mediator.Send(body, ct);
            return Results.Created($"/api/sales/customers/{customerId}/addresses/{addressId}", new { addressId });
        });

        group.MapPost("/customers/promote-from-account", async (PromoteAccountToCustomerCommand cmd, IMediator m, CancellationToken ct) =>
        {
            var id = await m.Send(cmd, ct);
            return Results.Created($"/api/sales/customers/{id}", new { id });
        });
    }
    
}

// ── Request records ───────────────────────────────────────────────────────────

public sealed record CreateQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid? OpportunityId,
    string QuoteNumber,
    DateOnly ValidUntil,
    string? Notes = null,
    Guid? AccountId = null,
    Guid? ContactId = null,
    Guid? SalesRepUserId = null,
    Guid? PriceBookId = null,
    string? NumberBase = null,
    string? RevisionLabel = null);

public sealed record CreateProductApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string CurrencyCode,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    string? ProductCode = null,
    Guid? ProductFamilyId = null,
    string PricingMethod = "List",
    bool IsOptional = false,
    bool IsTaxable = true,
    string UnitOfMeasure = "Each",
    int? WarrantyMonths = null,
    Guid? ProductCategoryId = null);

public sealed record UpdateProductApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string CurrencyCode,
    string UnitOfMeasure,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    string? ProductCode = null,
    Guid? ProductFamilyId = null,
    int? WarrantyMonths = null,
    string? PricingMethod = null,
    decimal? DefaultQuantity = null,
    Guid? ProductCategoryId = null);

public sealed record CloneProductApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    string? NewName = null);

public sealed record CreateProductBundleApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    IReadOnlyList<ProductBundleComponentInput> Components,
    string RollUpPricingBehavior = "Sum");

public sealed record AddBundleComponentApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid ActorUserId, string ActorDisplayName, string ActorEmail,
    ProductBundleComponentInput Component);

public sealed record UpdateBundleComponentApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid ActorUserId, string ActorDisplayName, string ActorEmail,
    decimal DefaultQuantity, decimal? MinQuantity, decimal? MaxQuantity,
    bool IsRequired, bool IsPriceRolledUp);

public sealed record MoveBundleComponentApiRequest(Guid TenantId, Guid BusinessUnitId, int Direction);

public sealed record UpdatePriceBookEntryApiRequest(Guid TenantId, decimal UnitPrice, string CurrencyCode);

public sealed record ProductLifecycleApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record CreateProductFamilyApiRequest(
    Guid TenantId,
    string Name,
    string? Description = null,
    int SortOrder = 0);

public sealed record AddQuoteLineApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId = null,
    Guid? PriceBookId = null);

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

public sealed record CreatePriceRuleApiRequest(
    Guid TenantId,
    string Name,
    decimal DiscountPercent,
    Guid? BusinessUnitId = null,
    int Priority = 0);

public sealed record AddPriceRuleConditionApiRequest(
    Guid TenantId,
    string FieldName,
    string Operator,
    string Value);

public sealed record CreateDiscountScheduleApiRequest(
    Guid TenantId,
    string Name,
    Guid? BusinessUnitId = null,
    DateTimeOffset? EffectiveFrom = null,
    DateTimeOffset? EffectiveTo = null);

public sealed record AddDiscountScheduleTierApiRequest(
    Guid TenantId,
    decimal MinQuantity,
    decimal? MaxQuantity,
    decimal DiscountPercent);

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

public sealed record UpdateQuoteHeaderApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid? AccountId = null,
    Guid? ContactId = null,
    Guid? SalesRepUserId = null,
    decimal? AdditionalDiscountPercent = null,
    decimal? MarkupPercent = null);
public sealed record UpdateQuoteNotesApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string? Notes);

public sealed record AddBundleToQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductBundleId,
    Guid PriceBookId,
    int Quantity,
    IReadOnlyList<Guid>? SelectedOptionalComponentIds = null,
    string? GroupName = null);
public sealed record CloneQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string? NewQuoteNumber = null);
public sealed record UpdateQuoteLineQuantityApiRequest(Guid TenantId, Guid BusinessUnitId, int Quantity);
public sealed record SetQuotePriceBookApiRequest(Guid TenantId, Guid BusinessUnitId, Guid PriceBookId);