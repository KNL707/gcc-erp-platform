using System.Text.Json;
using System.Text.RegularExpressions;
using IESEnterprise.Api.Ai;
using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.AuditLog.Application.Queries;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using MediatR;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// AI call-level telemetry (legacy) + My AI Activity + AI Audit Explorer.
/// </summary>
public static class AiAuditEndpoints
{
    private static readonly Regex FeatureKeyPattern = new(@"^[A-Za-z0-9_.\-]{1,100}$", RegexOptions.Compiled);

    public static void MapAiAuditEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auditlog/record-ai-call", async (
            AiCallAuditRequest req, HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
            AiAuditRateLimiter rateLimiter, IMediator mediator, CancellationToken ct) =>
        {
            if (!AiWorkflowEndpoints.TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            if (!rateLimiter.TryAcquire(caller.UserId))
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);

            var featureKey = req?.FeatureKey ?? string.Empty;
            if (req is null || !FeatureKeyPattern.IsMatch(featureKey))
                return Results.BadRequest(new { errors = new[] { "featureKey is required (letters, digits, . _ -)." } });

            var buId = req.BusinessUnitId ?? Guid.Empty;
            if (buId != Guid.Empty)
            {
                var allowed = (http.User.FindFirst("allowed_bus")?.Value ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(v => Guid.TryParse(v, out var g) ? g : Guid.Empty);
                if (!allowed.Contains(buId))
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var displayName = http.User.FindFirst("name")?.Value
                ?? http.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value
                ?? "Unknown";
            var email = http.User.FindFirst("email")?.Value ?? string.Empty;

            var model = Trunc(req.ModelUsed, 100);
            var error = req.Error is null ? null : Trunc(req.Error, 500);
            var latency = Math.Clamp(req.LatencyMs, 0, 3_600_000);

            var id = await mediator.Send(new RecordAuditEntryCommand(
                TenantId: caller.TenantId, TenantSlug: caller.TenantSlug,
                BusinessUnitId: buId, SourceContext: "AiAssist",
                Action: req.Succeeded ? $"ai.{featureKey}.succeeded" : $"ai.{featureKey}.failed",
                ActorUserId: caller.UserId, ActorDisplayName: displayName, ActorEmail: email,
                EntityType: "AiFeatureCall", EntityId: featureKey,
                EntityDescription: $"model={model}, latencyMs={latency}" + (error is null ? "" : $", error={error}"),
                DetailsJson: JsonSerializer.Serialize(new { model, latencyMs = latency, req.Succeeded, error })), ct);

            return Results.Ok(id);
        }).WithTags("AuditLog").AllowAnonymous();

        // S3-5 — My AI Activity (current user only; no userId query param)
        app.MapGet("/api/auditlog/my-ai-activity", async (
            int? take,
            HttpContext http,
            ICurrentUser currentUser,
            ITenantContext tenantContext,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!AiWorkflowEndpoints.TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            var items = await mediator.Send(
                new ListMyAiActivityQuery(
                    caller.TenantId,
                    caller.TenantSlug,
                    caller.UserId,
                    take ?? 50),
                ct);

            return Results.Ok(items);
        }).WithTags("AuditLog").RequireAuthorization();

        // S6 — AI Audit Explorer (permission-gated; no elevated userId without canReadAll)
        app.MapGet("/api/auditlog/ai-explorer", async (
            string? changeOrigin,
            string? feature,
            string? path,
            string? entityType,
            Guid? actorUserId,
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            int? take,
            HttpContext http,
            ICurrentUser currentUser,
            ITenantContext tenantContext,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!AiWorkflowEndpoints.TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            var canReadAll =
                http.User.HasClaim("permission", "Report:Ops.AuditActivity")
                || http.User.HasClaim("permissions", "Report:Ops.AuditActivity")
                || http.User.IsInRole("Admin");

            var allowedBus = (http.User.FindFirst("allowed_bus")?.Value ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(v => Guid.TryParse(v, out var g) ? g : Guid.Empty)
                .Where(g => g != Guid.Empty)
                .ToList();

            var items = await mediator.Send(
                new ListAiAuditExplorerQuery(
                    caller.TenantId,
                    caller.TenantSlug,
                    caller.UserId,
                    canReadAll,
                    allowedBus,
                    changeOrigin,
                    feature,
                    path,
                    entityType,
                    actorUserId,
                    fromUtc,
                    toUtc,
                    take ?? 100),
                ct);

            return Results.Ok(items);
        }).WithTags("AuditLog").RequireAuthorization();
    }

    private static string Trunc(string? v, int max) =>
        string.IsNullOrEmpty(v) ? string.Empty : (v.Length <= max ? v : v[..max]);
}

public sealed record AiCallAuditRequest(
    string FeatureKey, Guid? BusinessUnitId, bool Succeeded, string? ModelUsed, int LatencyMs, string? Error);
