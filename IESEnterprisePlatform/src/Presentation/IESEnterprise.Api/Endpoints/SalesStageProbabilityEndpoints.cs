using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// FC-3 — stage probability configuration API.
/// Call MapSalesStageProbabilityEndpoints from Program.cs after MapSalesEndpoints.
/// </summary>
public static class SalesStageProbabilityEndpoints
{
    public static IEndpointRouteBuilder MapSalesStageProbabilityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sales")
            .WithTags("Sales")
            .AllowAnonymous(); // Phase 1 — same as MapSalesEndpoints

        // GET /api/sales/stage-probabilities?tenantId=&businessUnitId=
        group.MapGet("/stage-probabilities", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid? businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(
                new ListStageProbabilitiesQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("ListStageProbabilities");

        // PUT /api/sales/stage-probabilities
        group.MapPut("/stage-probabilities", async (
            [FromBody] SetStageProbabilityApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            if (string.IsNullOrWhiteSpace(req.Stage))
                return Results.BadRequest(new { errors = new[] { "stage is required." } });

            try
            {
                await mediator.Send(new SetStageProbabilityCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.Stage,
                    req.ProbabilityPercent,
                    req.IsApproved,
                    req.UpdatedByUserId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("SetStageProbability");

        // POST /api/sales/stage-probabilities/recompute
        group.MapPost("/stage-probabilities/recompute", async (
            [FromBody] RecomputeStageProbabilitiesApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var updated = await mediator.Send(
                new RecomputeOpenPipelineProbabilitiesCommand(req.TenantId, req.BusinessUnitId), ct);
            return Results.Ok(new { updatedCount = updated });
        }).WithName("RecomputeOpenPipelineProbabilities");

        return app;
    }
}

public sealed record SetStageProbabilityApiRequest(
    Guid TenantId,
    string Stage,
    decimal ProbabilityPercent,
    bool IsApproved,
    Guid? BusinessUnitId = null,
    Guid? UpdatedByUserId = null);

public sealed record RecomputeStageProbabilitiesApiRequest(
    Guid TenantId,
    Guid? BusinessUnitId = null);
