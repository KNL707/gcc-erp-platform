using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace IESEnterprise.SalesManagement.Infrastructure.Endpoints;

/// <summary>CM-12 — hierarchy, exposure, merge.</summary>
public static class CustomerCm12Endpoints
{
    public static IEndpointRouteBuilder MapCustomerCm12Endpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sales/customers").WithTags("Customers");

        g.MapGet("/{customerId:guid}/hierarchy", async (
            Guid customerId, Guid tenantId, IMediator mediator, CancellationToken ct) =>
        {
            var nodes = await mediator.Send(new GetCustomerHierarchyQuery(tenantId, customerId), ct);
            return Results.Ok(nodes);
        });

        g.MapGet("/{customerId:guid}/exposure", async (
            Guid customerId, Guid tenantId, IMediator mediator, CancellationToken ct) =>
        {
            var dto = await mediator.Send(new GetCustomerExposureQuery(tenantId, customerId), ct);
            return dto is null ? Results.NotFound() : Results.Ok(dto);
        });

        g.MapPost("/merge", async (
            MergeCustomersCommand body, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(body, ct);
            return Results.NoContent();
        });

        return app;
    }
}
