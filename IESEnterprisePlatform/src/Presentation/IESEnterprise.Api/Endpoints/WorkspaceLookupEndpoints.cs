using IESEnterprise.Platform.Provisioning.Application.Queries;
using MediatR;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// R2 — Subdomain-First Tenant Resolution plan. Pre-authentication, cross-tenant
/// email lookup for the bare-domain "Forgot your workspace?" flow (R4).
/// Deliberately separate from TenantEndpoints.cs (that file is scoped to
/// Session 8 work) and from /api/tenants (that group is tenant-management,
/// not a public lookup). Rate-limited at the endpoint, not via [Permission] —
/// this runs before any tenant or user context exists.
/// </summary>
public static class WorkspaceLookupEndpoints
{
    public static IEndpointRouteBuilder MapWorkspaceLookupEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/account/find-workspaces", async (
            FindWorkspacesRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var results = await mediator.Send(new FindWorkspacesForEmailQuery(req.Email), ct);
            // Always 200, even for zero results — see FindWorkspacesForEmailHandler's
            // comment on the enumeration-oracle risk this avoids.
            return Results.Ok(results);
        })
        .RequireRateLimiting("WorkspaceLookup")
        .AllowAnonymous();

        return app;
    }
}

public sealed record FindWorkspacesRequest(string Email);