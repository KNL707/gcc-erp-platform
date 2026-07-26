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
                req.QuoteNumber, req.ValidUntil, req.Notes,
                req.AccountId, req.ContactId, req.SalesRepUserId), ct);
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
            var id = await mediator.Send(new CreateProductCommand(
                req.TenantId, req.BusinessUnitId, req.Name, req.CurrencyCode,
                req.ProductCode, req.ProductFamilyId, req.PricingMethod,
                req.IsOptional, req.IsTaxable), ct);
            return Results.Ok(id);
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


    }
}

// ── Request records ───────────────────────────────────────────────────────────

public sealed record CreateQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string QuoteNumber,
    DateOnly ValidUntil,
    string? Notes = null,
    Guid? AccountId = null,
    Guid? ContactId = null,
    Guid? SalesRepUserId = null);

public sealed record CreateProductApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string CurrencyCode,
    string? ProductCode = null,
    Guid? ProductFamilyId = null,
    string PricingMethod = "List",
    bool IsOptional = false,
    bool IsTaxable = true);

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