// New, additive endpoint file — call app.MapProductCatalogEndpoints() from
// wherever the existing /api/sales endpoints are registered in Program.cs.
// AllowAnonymous() throughout, matching Phase 1 rule 5.23. [FromQuery] on
// every non-route Guid per rule 5.19.

using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class ProductCatalogEndpoints
{
    public static void MapProductCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var categories = app.MapGroup("/api/sales/product-categories").WithTags("ProductCategories").AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>();

        categories.MapGet("", async ([FromQuery] Guid tenantId, IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            return Results.Ok(await mediator.Send(new ListProductCategoriesQuery(tenantId), ct));
        });

        categories.MapPost("", async (CreateProductCategoryRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateProductCategoryCommand(
                req.TenantId, req.Name, req.ParentCategoryId, req.SortOrder), ct);
            return Results.Created($"/api/sales/product-categories/{id}", id);
        });

        categories.MapPut("/{id:guid}/deactivate", async (Guid id, DeactivateProductCategoryRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeactivateProductCategoryCommand(req.TenantId, id), ct);
            return Results.NoContent();
        });

        var tags = app.MapGroup("/api/sales/tags").WithTags("Tags").AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>();

        tags.MapGet("", async ([FromQuery] Guid tenantId, IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            return Results.Ok(await mediator.Send(new ListTagsQuery(tenantId), ct));
        });

        tags.MapPost("", async (CreateTagRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateTagCommand(req.TenantId, req.Name), ct);
            return Results.Created($"/api/sales/tags/{id}", id);
        });

        var productTags = app.MapGroup("/api/sales/products").WithTags("ProductTags").AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>();

        productTags.MapPost("/{productId:guid}/tags", async (Guid productId, AddProductTagRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new AddProductTagCommand(req.TenantId, productId, req.TagId), ct);
            return Results.Created($"/api/sales/products/{productId}/tags/{req.TagId}", id);
        });

        productTags.MapDelete("/{productId:guid}/tags/{tagId:guid}", async (
            Guid productId, Guid tagId, [FromQuery] Guid tenantId, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new RemoveProductTagCommand(tenantId, productId, tagId), ct);
            return Results.NoContent();
        });

        productTags.MapPut("/{productId:guid}/lifecycle", async (Guid productId, TransitionProductLifecycleRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new TransitionProductLifecycleCommand(
                req.TenantId, req.BusinessUnitId, productId, req.NextStatus), ct);
            return Results.NoContent();
        });


        productTags.MapPost("/{productId:guid}/bundle/components", async (Guid productId, AddBundleComponentRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new AddBundleComponentCommand(
                req.TenantId, req.BusinessUnitId, productId,
                req.ActorUserId, req.ActorDisplayName, req.ActorEmail,
                req.Component), ct);
            return Results.Created($"/api/sales/products/bundle/components/{id}", id);
        });

        var bundleComponents = app.MapGroup("/api/sales/products/bundle/components").WithTags("ProductBundleComponents").AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>();

        bundleComponents.MapPut("/{componentId:guid}", async (Guid componentId, UpdateBundleComponentRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new UpdateBundleComponentCommand(
                req.TenantId, req.BusinessUnitId, componentId,
                req.ActorUserId, req.ActorDisplayName, req.ActorEmail,
                req.DefaultQuantity, req.MinQuantity, req.MaxQuantity, req.IsRequired, req.IsPriceRolledUp), ct);
            return Results.NoContent();
        });

        bundleComponents.MapDelete("/{componentId:guid}", async (
            Guid componentId, [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            [FromQuery] Guid actorUserId, [FromQuery] string actorDisplayName, [FromQuery] string actorEmail,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new RemoveBundleComponentCommand(
                tenantId, businessUnitId, componentId, actorUserId, actorDisplayName, actorEmail), ct);
            return Results.NoContent();
        });

        bundleComponents.MapPut("/{componentId:guid}/move", async (Guid componentId, MoveBundleComponentRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new MoveBundleComponentCommand(
                req.TenantId, req.BusinessUnitId, componentId, req.Direction), ct);
            return Results.NoContent();
        });

        var unitsOfMeasure = app.MapGroup("/api/sales/units-of-measure").WithTags("UnitsOfMeasure").AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>();

        unitsOfMeasure.MapGet("", async ([FromQuery] Guid tenantId, IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            return Results.Ok(await mediator.Send(new ListUnitOfMeasuresQuery(tenantId), ct));
        });

        unitsOfMeasure.MapPost("", async (CreateUnitOfMeasureRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateUnitOfMeasureCommand(req.TenantId, req.Name, req.Description, req.SortOrder), ct);
            return Results.Created($"/api/sales/units-of-measure/{id}", id);
        });

        unitsOfMeasure.MapPut("/{id:guid}/deactivate", async (Guid id, DeactivateUnitOfMeasureRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeactivateUnitOfMeasureCommand(req.TenantId, id), ct);
            return Results.NoContent();
        });

        var exportGroup = app.MapGroup("/api/sales/products").WithTags("ProductsExport").AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>();

        exportGroup.MapGet("/export", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId, IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });

            var products = await mediator.Send(new ListProductsQuery(tenantId, businessUnitId), ct);

            using var workbook = new ClosedXML.Excel.XLWorkbook();
            var sheet = workbook.Worksheets.Add("Products");

            string[] headers = ["Name", "Code", "Category", "Pricing Method", "Lifecycle", "Bundle"];
            for (var i = 0; i < headers.Length; i++)
                sheet.Cell(1, i + 1).Value = headers[i];

            var row = 2;
            foreach (var p in products)
            {
                sheet.Cell(row, 1).Value = p.Name;
                sheet.Cell(row, 2).Value = p.ProductCode ?? "";
                sheet.Cell(row, 3).Value = p.CategoryPath ?? "";
                sheet.Cell(row, 4).Value = p.PricingMethod;
                sheet.Cell(row, 5).Value = p.LifecycleStatus;
                sheet.Cell(row, 6).Value = p.IsBundleParent ? "Yes" : "No";
                row++;
            }
            sheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;

            return Results.File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"products-{DateTime.UtcNow:yyyyMMdd}.xlsx");
        });
    }
}

// Request records for the endpoints above — these must be IDENTICAL in shape
// to the client-side records of the same name in ApiClient.cs (they're
// literally what gets deserialized from the client's POST/PUT body). I
// control both sides this time, so they match by construction rather than
// by hoping.
public sealed record CreateProductCategoryRequest(Guid TenantId, string Name, Guid? ParentCategoryId, int SortOrder);
public sealed record DeactivateProductCategoryRequest(Guid TenantId);
public sealed record CreateTagRequest(Guid TenantId, string Name);
public sealed record AddProductTagRequest(Guid TenantId, Guid TagId);
public sealed record TransitionProductLifecycleRequest(Guid TenantId, Guid BusinessUnitId, string NextStatus);

// Reusing the SAME nested-input record name as CreateProductBundleRequest
// already uses server-side (confirmed present — see SalesQueries.cs /
// existing CreateProductBundleAsync in ApiClient.cs) rather than inventing
// a second, differently-named shape for the same concept.
// ProductBundleComponentInput is NOT declared here — it already exists in
// IESEnterprise.SalesManagement.Application.Commands (confirmed by the
// CS1503 you hit: SalesEndpoints.cs already depends on that exact type via
// its own `using`). Declaring a second one in this namespace shadowed the
// real one for every file sharing this namespace, including SalesEndpoints.cs
// itself. Reusing the real type below instead.

public sealed record AddBundleComponentRequest(
    Guid TenantId, Guid BusinessUnitId, Guid ActorUserId, string ActorDisplayName, string ActorEmail,
    ProductBundleComponentInput Component);

public sealed record UpdateBundleComponentRequest(
    Guid TenantId, Guid BusinessUnitId, Guid ActorUserId, string ActorDisplayName, string ActorEmail,
    decimal DefaultQuantity, decimal? MinQuantity, decimal? MaxQuantity, bool IsRequired, bool IsPriceRolledUp);

public sealed record MoveBundleComponentRequest(Guid TenantId, Guid BusinessUnitId, int Direction);

public sealed record CreateUnitOfMeasureRequest(Guid TenantId, string Name, string? Description, int SortOrder);
public sealed record DeactivateUnitOfMeasureRequest(Guid TenantId);