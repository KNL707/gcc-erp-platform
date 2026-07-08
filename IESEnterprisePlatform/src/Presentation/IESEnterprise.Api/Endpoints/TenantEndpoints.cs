using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Platform.Provisioning.Application.Commands;
using MediatR;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// Session 8 endpoints only. Existing Tenant CRUD (create/list/suspend/reactivate)
/// is not migrated here — it lives wherever it's currently mapped (inline in
/// Program.cs, per the codebase's current state). Confirm before consolidating.
/// </summary>
public static class TenantEndpoints
{
    public static IEndpointRouteBuilder MapTenantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tenants").WithTags("Tenants").AllowAnonymous();

        // ── POST /api/tenants/{id}/deprovision ────────────────────────────
        group.MapPost("/{id:guid}/deprovision", async (
            Guid id,
            DeprovisionTenantApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new DeprovisionTenantCommand(id, req.Reason), ct);
            return Results.NoContent();
        });

        // ── POST /api/tenants/{id}/export ─────────────────────────────────
        // Returns the local file path of the written dossier ZIP (Decision #2 —
        // no SAS URL, local-file-only).
        group.MapPost("/{id:guid}/export", async (
            Guid id,
            IMediator m, CancellationToken ct) =>
        {
            var filePath = await m.Send(new ExportTenantDataCommand(id), ct);
            return Results.Ok(new { filePath });
        });

        return app;
    }
}

public sealed record DeprovisionTenantApiRequest(string Reason);