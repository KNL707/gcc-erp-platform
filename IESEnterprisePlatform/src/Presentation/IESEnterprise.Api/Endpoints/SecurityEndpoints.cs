
// IESEnterprise.Api.Endpoints — SecurityEndpoints.cs
using IESEnterprise.SecurityAndAccess.Application.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Validation.AspNetCore;

namespace IESEnterprise.Api.Endpoints;

public static class SecurityEndpoints
{
    public static IEndpointRouteBuilder MapSecurityEndpoints(this IEndpointRouteBuilder app)
    {
        // Bearer token required — ApiClient attaches Authorization: Bearer <token>
        // from BearerTokenAccessor (populated by BlazorCurrentUserContext.InitialiseAsync).
        var group = app
            .MapGroup("/api/security")
            .WithTags("Security")
            .RequireAuthorization(policy => policy
                .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());

        // ── GET /api/security/users?tenantId=&page=&pageSize=&isActive=&search= ──
        // ApiClient.ListUsersAsync sends these exact query params.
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
        // ApiClient.CreateUserAsync sends CreateUserRequest(TenantId, Email, FullName, Password).
        // CreateUserCommand signature: (TenantId, Email, FullName, Password) — 4 params only.
        group.MapPost("/users", async (
            CreateUserApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            var id = await m.Send(
                new CreateUserCommand(req.TenantId, req.Email, req.FullName, req.Password), ct);
            return Results.Created($"/api/security/users/{id}", id);
        });

        // ── PUT /api/security/users/{userId}/full-name ────────────────────────
        // ApiClient sends UpdateUserFullNameRequest(TenantId, UserId, NewFullName).
        group.MapPut("/users/{userId:guid}/full-name", async (
            Guid userId,
            UpdateUserFullNameApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new UpdateUserFullNameCommand(req.TenantId, userId, req.NewFullName), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/deactivate ──────────────────────
        // ApiClient sends DeactivateUserRequest(TenantId, UserId, RequestingUserId) as body.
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
        // ApiClient sends ReactivateUserRequest(TenantId, UserId) as body.
        group.MapPost("/users/{userId:guid}/reactivate", async (
            Guid userId,
            ReactivateUserApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new ReactivateUserCommand(req.TenantId, userId), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/reset-password ──────────────────
        // ApiClient sends ResetUserPasswordRequest(TenantId, UserId, NewPassword) as body.
        group.MapPost("/users/{userId:guid}/reset-password", async (
            Guid userId,
            ResetUserPasswordApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new ResetUserPasswordCommand(req.TenantId, userId, req.NewPassword), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/roles ───────────────────────────
        // ApiClient sends AssignRoleToUserRequest(TenantId, UserId, RoleId, BusinessUnitId).
        // AssignRoleToUserCommand signature: (TenantId, UserId, RoleId, BusinessUnitId).
        group.MapPost("/users/{userId:guid}/roles", async (
            Guid userId,
            AssignRoleApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            var assignmentId = await m.Send(
                new AssignRoleToUserCommand(req.TenantId, userId, req.RoleId), ct);
            return Results.Created($"/api/security/users/{userId}/roles/{assignmentId}", assignmentId);
        });

        // ── DELETE /api/security/users/{userId}/roles/{assignmentId}?tenantId= ─
        group.MapDelete("/users/{userId:guid}/roles/{assignmentId:guid}", async (
            Guid userId,
            Guid assignmentId,
            [FromQuery] Guid tenantId,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            await m.Send(new RevokeRoleFromUserCommand(tenantId, userId, assignmentId), ct);
            return Results.NoContent();
        });

        // ── POST /api/security/users/{userId}/policies ────────────────────────
        // ApiClient sends AssignDataAccessPolicyToUserRequest(TenantId, UserId, PolicyId).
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

        // ── GET /api/security/roles?tenantId= ────────────────────────────────
        group.MapGet("/roles", async (
            [FromQuery] Guid tenantId,
            IMediator m, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await m.Send(new ListApplicationRolesQuery(tenantId), ct);
            return Results.Ok(result);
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
        // ApiClient sends CreateDataAccessPolicyRequest(TenantId, Name, BuIds, LeIds).
        group.MapPost("/policies", async (
            CreateDataAccessPolicyApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            var id = await m.Send(new CreateDataAccessPolicyCommand(
                req.TenantId, req.Name,
                req.AllowedBusinessUnitIds ?? [],
                req.AllowedLegalEntityIds ?? []), ct);
            return Results.Created($"api/security/policies/{id}", id);
        });

        // ── PUT /api/security/policies/{policyId} ─────────────────────────────
        // ApiClient sends UpdateDataAccessPolicyRequest(TenantId, PolicyId, Name, BuIds, LeIds).
        group.MapPut("/policies/{policyId:guid}", async (
            Guid policyId,
            UpdateDataAccessPolicyApiRequest req,
            IMediator m, CancellationToken ct) =>
        {
            await m.Send(new UpdateDataAccessPolicyCommand(
                req.TenantId, policyId, req.Name,
                req.AllowedBusinessUnitIds ?? [],
                req.AllowedLegalEntityIds ?? []), ct);
            return Results.NoContent();
        });

        return app;
    }
}

// =============================================================================
// API-SIDE REQUEST RECORDS
// Parallel contracts to ApiClient DTOs — same shape, separate namespace.
// Named with "Api" suffix to avoid collision with Application layer commands.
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

public sealed record CreateDataAccessPolicyApiRequest(
    Guid TenantId, string Name,
    List<Guid>? AllowedBusinessUnitIds = null,
    List<Guid>? AllowedLegalEntityIds = null);

public sealed record UpdateDataAccessPolicyApiRequest(
    Guid TenantId, string Name,
    List<Guid>? AllowedBusinessUnitIds = null,
    List<Guid>? AllowedLegalEntityIds = null);