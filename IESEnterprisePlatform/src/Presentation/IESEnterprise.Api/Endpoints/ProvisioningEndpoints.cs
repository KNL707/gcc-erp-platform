using IESEnterprise.Platform.Provisioning.Application.Commands;
using IESEnterprise.Platform.Provisioning.Application.Commands.ApproveTenant;
using IESEnterprise.Platform.Provisioning.Application.Commands.ReactivateTenant;
using IESEnterprise.Platform.Provisioning.Application.Commands.RejectTenant;
using IESEnterprise.Platform.Provisioning.Application.Commands.SubmitTenantForApproval;
using IESEnterprise.Platform.Provisioning.Application.Commands.SuspendTenant;
using IESEnterprise.Platform.Provisioning.Application.Queries;
using IESEnterprise.Platform.Provisioning.Application.Queries.ListPendingApprovalTenants;
using IESEnterprise.Platform.Provisioning.Application.Queries.ListTenants;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class ProvisioningEndpoints
{
    public static IEndpointRouteBuilder MapProvisioningEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tenants")
                       .WithTags("Tenants");

        // GET /api/tenants?search=&status=
        // Returns all tenants matching the optional filters.
        // OpsPortal TenantList screen calls this on load and on filter change.
        group.MapGet("/", async (
            [FromQuery] string? search,
            [FromQuery] string? status,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListTenantsQuery(search, status), ct);
            return Results.Ok(result);
        }).AllowAnonymous();

        // GET /api/tenants/{id}
        // Returns full tenant detail. OpsPortal TenantDetail screen calls this.
        group.MapGet("/{id:guid}", async (
            Guid id,
            IMediator mediator,
            CancellationToken ct) =>
        {
            // GetTenantQuery returns TenantResponse — wrap as detail DTO for the caller
            var result = await mediator.Send(new GetTenantQuery(id), ct);
            return Results.Ok(result);
        }).AllowAnonymous();

        // POST /api/tenants
        // Creates a new tenant. OpsPortal CreateTenant screen calls this.
        // CreateTenantCommand: Slug, CompanyName, OwnerEmail, TierCode, TemplateCode, EnabledModules
        // Valid TierCode values: "Isolated", "Standard"  (NOT "Silo")
        group.MapPost("/", async (
            [FromBody] CreateTenantApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new CreateTenantCommand(
                request.Slug,
                request.CompanyName,
                request.OwnerEmail,
                request.TierCode,
                request.TemplateCode,
                request.EnabledModules), ct);

            return Results.Created($"/api/tenants/{result.TenantId}", result);
        }).AllowAnonymous();

        // PUT /api/tenants/{id}/suspend
        // Suspends an active tenant. SuspendTenantCommand requires a Reason.
        group.MapPut("/{id:guid}/suspend", async (
            Guid id,
            [FromBody] SuspendTenantApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new SuspendTenantCommand(id, request.Reason), ct);
            return Results.NoContent();
        }).AllowAnonymous();

        // PUT /api/tenants/{id}/reactivate
        // Reactivates a suspended tenant.
        group.MapPut("/{id:guid}/reactivate", async (
            Guid id,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ReactivateTenantCommand(id), ct);
            return Results.NoContent();
        }).AllowAnonymous();

        // ── Session 3 — ProvisioningStatus approval workflow ─────────────────

        // GET /api/tenants/pending-approval
        // Lists tenants awaiting approval with their recorded compliance checks.
        // OpsPortal Approvals screen calls this on load.
        group.MapGet("/pending-approval", async (
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListPendingApprovalTenantsQuery(), ct);
            return Results.Ok(result);
        }).AllowAnonymous();

        // POST /api/tenants/{id}/submit-for-approval
        // Draft -> PendingApproval. OpsPortal TenantDetail screen calls this.
        group.MapPost("/{id:guid}/submit-for-approval", async (
            Guid id,
            IMediator mediator,
            CancellationToken ct) =>
        { 
            try
            {
                await mediator.Send(new SubmitTenantForApprovalCommand(id), ct);
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                // Log the exception (you can use a logging framework here)
                Console.WriteLine($"Error submitting tenant for approval: {ex.Message}");
                return Results.Problem("An error occurred while submitting the tenant for approval.");
            }
        }).AllowAnonymous();

        // POST /api/tenants/{id}/approve
        // PendingApproval -> Approved. OpsPortal Approvals screen calls this.
        group.MapPost("/{id:guid}/approve", async (
            Guid id,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ApproveTenantCommand(id), ct);
            return Results.NoContent();
        }).AllowAnonymous();

        // POST /api/tenants/{id}/reject
        // PendingApproval -> Rejected. OpsPortal Approvals screen calls this.
        group.MapPost("/{id:guid}/reject", async (
            Guid id,
            [FromBody] RejectTenantApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new RejectTenantCommand(id, request.Reason), ct);
            return Results.NoContent();
        }).AllowAnonymous();

        return app;
    }
}

// ── API-side request records ──────────────────────────────────────────────────
// Parallel contracts to OpsPortal DTOs — same shape, different namespace.
// NEVER share these with the OpsPortal project (rule 5.18).

public sealed record CreateTenantApiRequest(
    string Slug,
    string CompanyName,
    string OwnerEmail,
    string TierCode,         // "Isolated" or "Standard"
    string TemplateCode,     // e.g. "UAE-Single", "KSA-Multi", "GCC-Multi"
    List<string> EnabledModules);

public sealed record SuspendTenantApiRequest(string Reason);

public sealed record RejectTenantApiRequest(string Reason);