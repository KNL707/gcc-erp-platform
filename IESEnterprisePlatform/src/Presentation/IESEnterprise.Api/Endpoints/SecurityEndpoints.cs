// IESEnterprise.Api.Endpoints — SecurityEndpoints.cs
using IESEnterprise.SecurityAndAccess.Application.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class SecurityEndpoints
{
    public static IEndpointRouteBuilder MapSecurityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/security")
            .WithTags("Security")
            .AllowAnonymous();

        // ── GET /api/security/users?tenantId=&page=&pageSize=&isActive=&search= ──
        group.MapGet("/users", async (
            [FromQuery] Guid tenantId,
            [FromQuery] int page,
            [FromQuery] int pageSize,
            [FromQuery] bool? isActive,
            [FromQuery] string? search,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await m.Send(
                new ListUsersQuery(tenantId, isActive, search, page, pageSize), ct);
            return Results.Ok(result);
        });

        // ── GET /api/security/users/{userId}?tenantId= ────────────────────────
        group.MapGet("/users/{userId:guid}", async (
            Guid userId,
            [FromQuery] Guid tenantId,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await m.Send(new GetUserDetailQuery(tenantId, userId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        // ── POST /api/security/users ──────────────────────────────────────────
        group.MapPost("/users", async (
            CreateUserApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            var id = await m.Send(
                new CreateUserCommand(req.TenantId, req.Email, req.FullName, req.Password), ct);
            return Results.Created($"/api/security/users/{id}", id);
        });

        // ── PUT /api/security/users/{userId}/full-name ────────────────────────
        group.MapPut("/users/{userId:guid}/full-name", async (
            Guid userId,
            UpdateUserFullNameApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new UpdateUserFullNameCommand(req.TenantId, userId, req.NewFullName), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/deactivate ──────────────────────
        group.MapPost("/users/{userId:guid}/deactivate", async (
            Guid userId,
            DeactivateUserApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(
                new DeactivateUserCommand(req.TenantId, userId, req.RequestingUserId), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/reactivate ──────────────────────
        group.MapPost("/users/{userId:guid}/reactivate", async (
            Guid userId,
            ReactivateUserApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new ReactivateUserCommand(req.TenantId, userId), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/reset-password ──────────────────
        group.MapPost("/users/{userId:guid}/reset-password", async (
            Guid userId,
            ResetUserPasswordApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new ResetUserPasswordCommand(req.TenantId, userId, req.NewPassword), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/roles ───────────────────────────
        // Roles are tenant-global (v8 architecture change) — no BusinessUnitId.
        group.MapPost("/users/{userId:guid}/roles", async (
            Guid userId,
            AssignRoleApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            var assignmentId = await m.Send(
                new AssignRoleToUserCommand(req.TenantId, userId, req.RoleId), ct);
            return Results.Created($"/api/security/users/{userId}/roles/{assignmentId}", assignmentId);
        });

        // ── DELETE /api/security/users/{userId}/roles/{roleId}?tenantId=&requestingUserId= ─
        // FIXED: RevokeRoleFromUserCommand is (TenantId, UserId, RoleId, RequestingUserId) —
        // BusinessUnitId does not exist on this command (removed in v8 global-roles change).
        // Previous param name "businessUnitId" never matched what ApiClient sends
        // ("requestingUserId"), so it always bound to Guid.Empty and the guard
        // rejected every request with 400 before reaching the handler.
        group.MapDelete("/users/{userId:guid}/roles/{roleId:guid}", async (
            Guid userId,
            Guid roleId,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid requestingUserId,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            if (requestingUserId == Guid.Empty) return Results.BadRequest("requestingUserId is required.");
            await m.Send(new RevokeRoleFromUserCommand(tenantId, userId, roleId, requestingUserId), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/policies ────────────────────────
        group.MapPost("/users/{userId:guid}/policies", async (
            Guid userId,
            AssignPolicyApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(
                new AssignDataAccessPolicyToUserCommand(req.TenantId, userId, req.PolicyId), ct);
            return Results.NoContent();
        });

        // ── DELETE /api/security/users/{userId}/policies/{policyId}?tenantId= ─
        // FIXED: RevokeDataAccessPolicyFromUserCommand is (TenantId, UserId, PolicyId) —
        // it does NOT take RequestingUserId. If ApiClient sends &requestingUserId=,
        // it is intentionally ignored here — there is no parameter to bind it to,
        // and no command field to pass it into. Only tenantId is required.
        group.MapDelete("/users/{userId:guid}/policies/{policyId:guid}", async (
            Guid userId,
            Guid policyId,
            [FromQuery] Guid tenantId,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            await m.Send(
                new RevokeDataAccessPolicyFromUserCommand(tenantId, userId, policyId), ct);
            return Results.NoContent();
        });

        // ── GET /api/security/users/by-role?tenantId=&roleName= ──────────────
        group.MapGet("/users/by-role", async (
            [FromQuery] Guid tenantId,
            [FromQuery] string roleName,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            if (string.IsNullOrWhiteSpace(roleName)) return Results.BadRequest("roleName is required.");
            var result = await m.Send(new ListUsersByRoleNameQuery(tenantId, roleName), ct);
            return Results.Ok(result);
        });

        // ── GET /api/security/roles?tenantId= ────────────────────────────────
        group.MapGet("/roles", async (
            [FromQuery] Guid tenantId,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await m.Send(new ListApplicationRolesQuery(tenantId), ct);
            return Results.Ok(result);
        });

        // ── POST /api/security/roles ──────────────────────────────────────────
        group.MapPost("/roles", async (
            CreateApplicationRoleApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            var id = await m.Send(new CreateApplicationRoleCommand(
                req.TenantId, req.Name, req.Description ?? string.Empty,
                req.ContextName, req.IsSystemRole,
                req.Permissions ?? []), ct);
            return Results.Created($"/api/security/roles/{id}", id);
        });

        // ── GET /api/security/policies?tenantId= ─────────────────────────────
        group.MapGet("/policies", async (
            [FromQuery] Guid tenantId,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await m.Send(new ListDataAccessPoliciesQuery(tenantId), ct);
            return Results.Ok(result);
        });

        // ── GET /api/security/policies/{policyId}?tenantId= ──────────────────
        group.MapGet("/policies/{policyId:guid}", async (
            Guid policyId,
            [FromQuery] Guid tenantId,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await m.Send(new GetDataAccessPolicyQuery(tenantId, policyId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        // ── POST /api/security/policies ───────────────────────────────────────
        group.MapPost("/policies", async (
            CreateDataAccessPolicyApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            var id = await m.Send(new CreateDataAccessPolicyCommand(
                req.TenantId, req.Name,
                string.Empty,
                req.AllowedBusinessUnitIds ?? new(),
                req.AllowedLegalEntityIds ?? new()), ct);

            return Results.Created($"/api/security/policies/{id}", id);
        });

        // ── PUT /api/security/policies/{policyId} ─────────────────────────────
        group.MapPut("/policies/{policyId:guid}", async (
            Guid policyId,
            UpdateDataAccessPolicyApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new UpdateDataAccessPolicyCommand(
                req.TenantId, policyId, req.Name, string.Empty,
                req.AllowedBusinessUnitIds ?? [],
                req.AllowedLegalEntityIds ?? []), ct);
            return Results.NoContent();
        });

        return app;
    }
}

// =============================================================================
// API-SIDE REQUEST RECORDS
// =============================================================================

public sealed record CreateUserApiRequest(
    Guid TenantId, string Email, string FullName, string Password);

public sealed record UpdateUserFullNameApiRequest(
    Guid TenantId, string NewFullName);

public sealed record DeactivateUserApiRequest(
    Guid TenantId, Guid RequestingUserId);

public sealed record ReactivateUserApiRequest(
    Guid TenantId);

public sealed record ResetUserPasswordApiRequest(
    Guid TenantId, string NewPassword);

public sealed record AssignRoleApiRequest(
    Guid TenantId, Guid RoleId, Guid BusinessUnitId);

public sealed record AssignPolicyApiRequest(
    Guid TenantId, Guid PolicyId);

public sealed record CreateApplicationRoleApiRequest(
    Guid TenantId, string Name, string ContextName,
    string? Description = null, bool IsSystemRole = false,
    List<string>? Permissions = null);

public sealed record CreateDataAccessPolicyApiRequest(
    Guid TenantId, string Name,
    List<Guid>? AllowedBusinessUnitIds = null,
    List<Guid>? AllowedLegalEntityIds = null);

public sealed record UpdateDataAccessPolicyApiRequest(
    Guid TenantId, string Name,
    List<Guid>? AllowedBusinessUnitIds = null,
    List<Guid>? AllowedLegalEntityIds = null);