using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SecurityAndAccess.Application.Ports;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P1-03b: read-only "is AI enabled for my tenant" for the Web chat path. Deliberately separate from
/// /api/ai/settings (which needs AiSettings:Manage) so ordinary users are not 403'd. Tenant comes from the token only.
/// </summary>
public static class AiStatusEndpoints
{
    public static void MapAiStatusEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/ai/status", async (
            HttpContext http, ICurrentUser currentUser, ITenantContext tenantContext,
            ITenantAiSettingsProvider settings, CancellationToken ct) =>
        {
            if (!AiWorkflowEndpoints.TryResolveCaller(http, currentUser, tenantContext, out var caller, out var failure))
                return failure!;

            var s = await settings.GetAsync(caller.TenantId, ct);
            return Results.Ok(new AiStatusResponse(s?.AiEnabled == true)); // unknown tenant => disabled
        }).WithTags("AiSettings").AllowAnonymous(); // Phase 1 rule 5.23; the handler rejects unauthenticated callers itself
    }
}

public sealed record AiStatusResponse(bool AiEnabled);