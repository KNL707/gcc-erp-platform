using IESEnterprise.AiOrchestration.Application.Commands;
using IESEnterprise.AiOrchestration.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class AiWorkflowEndpoints
{
    public static void MapAiWorkflowEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai/workflows").WithTags("AiWorkflow").AllowAnonymous(); // Phase 1 rule 5.23

        group.MapPost("/", async (
            [FromBody] CreateAiWorkflowDraftRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateAiWorkflowDraftCommand(
                req.TenantId, req.TenantSlug, req.BusinessUnitId, req.RequestedByUserId,
                req.RequestedByUserRoles, req.BearerToken, req.Goal), ct);
            return Results.Ok(id);
        });

        group.MapPost("/{runId:guid}/approve", async (
            Guid runId, [FromBody] ApproveAiWorkflowRunRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new ApproveAiWorkflowRunCommand(
                req.TenantId, req.TenantSlug, req.BusinessUnitId, runId,
                req.ApprovedByUserId, req.ApprovedByUserRoles), ct);
            return Results.NoContent();
        });

        group.MapPost("/{runId:guid}/reject", async (
            Guid runId, [FromBody] RejectAiWorkflowRunRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new RejectAiWorkflowRunCommand(
                req.TenantId, req.TenantSlug, req.BusinessUnitId, runId, req.Reason), ct);
            return Results.NoContent();
        });

        group.MapGet("/", async ([FromQuery] Guid tenantId, [FromQuery] string tenantSlug, [FromQuery] Guid requestedByUserId, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListAiWorkflowRunsForUserQuery(tenantId, tenantSlug, requestedByUserId), ct)));

    }
}

public sealed record CreateAiWorkflowDraftRequest(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid RequestedByUserId,
    IReadOnlyList<string> RequestedByUserRoles, string? BearerToken, string Goal);
public sealed record ApproveAiWorkflowRunRequest(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid ApprovedByUserId, IReadOnlyList<string> ApprovedByUserRoles);
public sealed record RejectAiWorkflowRunRequest(Guid TenantId, string TenantSlug, Guid BusinessUnitId, string Reason);