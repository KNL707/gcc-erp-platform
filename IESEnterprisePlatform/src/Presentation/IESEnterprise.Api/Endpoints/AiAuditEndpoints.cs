using System.Text.Json;
using System.Text.RegularExpressions;
using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using MediatR;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P1-06: the route the Web AiCallAuditSink was posting to did not exist. Tenant, actor and display name come from the
/// authenticated principal. The body carries only what the Web layer legitimately knows about the AI call.
/// </summary>
public static class AiAuditEndpoints
{
    private static readonly Regex FeatureKeyPattern = new(@"^[A-Za-z0-9_.\-]{1,100}$", RegexOptions.Compiled);

    public static void MapAiAuditEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auditlog/record-ai-call", async (
            AiCallAuditRequest req, HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
            IMediator mediator, CancellationToken ct) =>
        {
            if (!AiWorkflowEndpoints.TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            if (req is null || !FeatureKeyPattern.IsMatch(req.FeatureKey ?? string.Empty))
                return Results.BadRequest(new { errors = new[] { "featureKey is required (letters, digits, . _ -)." } });

            // A BU the caller does not hold must not be written into the audit trail under their name.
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
                Action: req.Succeeded ? $"ai.{req.FeatureKey}.succeeded" : $"ai.{req.FeatureKey}.failed",
                ActorUserId: caller.UserId, ActorDisplayName: displayName, ActorEmail: email,
                EntityType: "AiFeatureCall", EntityId: req.FeatureKey,
                EntityDescription: $"model={model}, latencyMs={latency}" + (error is null ? "" : $", error={error}"),
                DetailsJson: JsonSerializer.Serialize(new { model, latencyMs = latency, req.Succeeded, error })), ct);

            return Results.Ok(id);
        }).WithTags("AuditLog").AllowAnonymous(); // Phase 1 rule 5.23; handler rejects unauthenticated callers itself
    }

    private static string Trunc(string? v, int max) =>
        string.IsNullOrEmpty(v) ? string.Empty : (v.Length <= max ? v : v[..max]);
}

public sealed record AiCallAuditRequest(
    string FeatureKey, Guid? BusinessUnitId, bool Succeeded, string? ModelUsed, int LatencyMs, string? Error);