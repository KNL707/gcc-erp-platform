using System.Security.Claims;
using IESEnterprise.AiOrchestration.Application.Commands;
using IESEnterprise.AiOrchestration.Application.Queries;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// AI workflow endpoints.
///
/// P1-01 (security): identity is NEVER taken from the request body or query string.
/// The acting user, tenant, roles and bearer token are derived from the authenticated
/// principal and the resolved tenant context. The identity-shaped fields that still exist on the
/// request records (TenantId, TenantSlug, *UserId, *UserRoles, BearerToken) are accepted only so
/// existing callers keep compiling; the server ignores them. Remove them from the contracts in a
/// follow-up once the Web client has been updated.
///
/// The group stays AllowAnonymous at the routing level (Phase 1 rule 5.23) but every handler below
/// rejects unauthenticated callers explicitly.
/// </summary>
public static class AiWorkflowEndpoints
{
    public static void MapAiWorkflowEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai/workflows").WithTags("AiWorkflow").AllowAnonymous(); // Phase 1 rule 5.23

        group.MapPost("/", async (
            [FromBody] CreateAiWorkflowDraftRequest req,
            HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
            IMediator mediator, CancellationToken ct) =>
        {
            if (!TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            var id = await mediator.Send(new CreateAiWorkflowDraftCommand(
                caller.TenantId, caller.TenantSlug, req.BusinessUnitId, caller.UserId,
                caller.Roles, caller.BearerToken, req.Goal), ct);
            return Results.Ok(id);
        });

        group.MapPost("/{runId:guid}/approve", async (
            Guid runId, [FromBody] ApproveAiWorkflowRunRequest req,
            HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
            IMediator mediator, CancellationToken ct) =>
        {
            if (!TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            await mediator.Send(new ApproveAiWorkflowRunCommand(
                caller.TenantId, caller.TenantSlug, req.BusinessUnitId, runId,
                caller.UserId, caller.Roles), ct);
            return Results.NoContent();
        });

        group.MapPost("/{runId:guid}/reject", async (
            Guid runId, [FromBody] RejectAiWorkflowRunRequest req,
            HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
            IMediator mediator, CancellationToken ct) =>
        {
            if (!TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            await mediator.Send(new RejectAiWorkflowRunCommand(
                caller.TenantId, caller.TenantSlug, req.BusinessUnitId, runId, req.Reason), ct);
            return Results.NoContent();
        });

        // A single run. Visible to its requester, or to someone who may approve workflows in the run's business
        // unit (the reviewer needs to see the steps before approving). Anyone else gets 404, not 403, so run IDs
        // cannot be probed. The route did not exist before although the Web client has always called it.
        group.MapGet("/{runId:guid}", async (
            Guid runId, HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
            IPermissionService permissions, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            var run = await mediator.Send(new GetAiWorkflowRunQuery(caller.TenantId, caller.TenantSlug, runId), ct);
            if (run is null)
                return Results.NotFound();

            var canView = run.RequestedByUserId == caller.UserId
                || await permissions.HasAsync(
                    currentUser.Id, "AiWorkflow:Approve",
                    run.BusinessUnitId == Guid.Empty ? null : run.BusinessUnitId, ct);
            if (!canView)
                return Results.NotFound();

            return Results.Ok(run);
        });

        // tenantId / tenantSlug / requestedByUserId query parameters from older clients are ignored:
        // the list is always scoped to the authenticated caller.
        group.MapGet("/", async (
            HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
            IMediator mediator, CancellationToken ct) =>
        {
            if (!TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            return Results.Ok(await mediator.Send(
                new ListAiWorkflowRunsForUserQuery(caller.TenantId, caller.TenantSlug, caller.UserId), ct));
        });
    }

    internal sealed record Caller(
        Guid UserId, Guid TenantId, string TenantSlug, IReadOnlyList<string> Roles, string? BearerToken);

    /// <summary>
    /// Builds the caller identity from the authenticated principal. Fails closed:
    /// 401 when unauthenticated, 403 when the token's tenant differs from the resolved tenant.
    /// </summary>
    internal static bool TryResolveCaller(
        HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
        out Caller caller, out IResult? failure)
    {
        caller = null!;
        failure = null;

        if (!currentUser.IsAuthenticated)
        {
            failure = Results.Unauthorized();
            return false;
        }

        Guid userId;
        Guid tokenTenantId;
        Guid resolvedTenantId;
        string tenantSlug;
        try
        {
            userId = currentUser.Id.Value;
            tokenTenantId = currentUser.TenantId.Value;
            resolvedTenantId = tenantContext.CurrentTenantId.Value;
            tenantSlug = tenantContext.CurrentTenantSlug;
        }
        catch (InvalidOperationException)
        {
            // Missing sub / tenant_id claim, or tenant not resolved.
            failure = Results.Unauthorized();
            return false;
        }

        // The token's tenant must match the tenant this request resolved to (X-Tenant-Slug / subdomain).
        if (tokenTenantId != resolvedTenantId)
        {
            failure = Results.StatusCode(StatusCodes.Status403Forbidden);
            return false;
        }

        var roles = http.User.FindAll("role")
            .Concat(http.User.FindAll(ClaimTypes.Role))
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // The executor still replays the requester's own token until P1-02 replaces it with a
        // run-scoped credential. It is read from the Authorization header, never from the body.
        string? bearer = null;
        var header = http.Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            bearer = header["Bearer ".Length..].Trim();

        caller = new Caller(userId, tokenTenantId, tenantSlug, roles, bearer);
        return true;
    }
}

// Identity-shaped fields are retained for source compatibility with the Web client ONLY.
// The server ignores them (see class summary). BusinessUnitId, Goal and Reason are still honoured;
// the BU is authorised by the [Permission] / IBusinessUnitScoped pipeline.
public sealed record CreateAiWorkflowDraftRequest(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid RequestedByUserId,
    IReadOnlyList<string> RequestedByUserRoles, string? BearerToken, string Goal);
public sealed record ApproveAiWorkflowRunRequest(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid ApprovedByUserId, IReadOnlyList<string> ApprovedByUserRoles);
public sealed record RejectAiWorkflowRunRequest(Guid TenantId, string TenantSlug, Guid BusinessUnitId, string Reason);
