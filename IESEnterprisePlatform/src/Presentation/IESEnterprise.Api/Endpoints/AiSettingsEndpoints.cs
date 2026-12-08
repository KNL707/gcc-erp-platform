using IESEnterprise.Api.Ai;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P1-04 + P7-01: tenant AI settings (kill switch, provider, autonomy opt-in).
/// Gated by "AiSettings:Manage". Autonomy defaults off and never enables write tools.
/// </summary>
public static class AiSettingsEndpoints
{
    public const string ManagePermission = "AiSettings:Manage";
    private static readonly string[] AllowedProviders = ["Ollama"];

    public static void MapAiSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai/settings").WithTags("AiSettings").AllowAnonymous();

        group.MapGet("/", async (
            ICurrentUser currentUser, ITenantContext tenantContext, IPermissionService permissions,
            ITenantRepository tenants, CancellationToken ct) =>
        {
            var gate = await AuthoriseAsync(currentUser, tenantContext, permissions, ct);
            if (gate is not null) return gate;

            var tenant = await tenants.FindByIdAsync(new TenantId(tenantContext.CurrentTenantId.Value), ct);
            return tenant is null
                ? Results.NotFound()
                : Results.Ok(new AiSettingsResponse(
                    tenant.AiEnabled,
                    tenant.PreferredAiProvider,
                    AllowedProviders,
                    tenant.AutonomyEnabled,
                    AiAutonomyActions.FromStorage(tenant.AutonomyAllowedActions),
                    AiAutonomyActions.Known.OrderBy(x => x).ToList()));
        });

        group.MapPut("/", async (
            [FromBody] UpdateAiSettingsRequest req,
            ICurrentUser currentUser, ITenantContext tenantContext, IPermissionService permissions,
            ITenantRepository tenants, IMemoryCache cache, ILoggerFactory loggerFactory, CancellationToken ct) =>
        {
            var gate = await AuthoriseAsync(currentUser, tenantContext, permissions, ct);
            if (gate is not null) return gate;

            var provider = string.IsNullOrWhiteSpace(req.PreferredProvider) ? null : req.PreferredProvider.Trim();
            if (provider is not null && !AllowedProviders.Contains(provider, StringComparer.OrdinalIgnoreCase))
                return Results.BadRequest(new
                {
                    errors = new[] { $"Provider '{provider}' is not allowed. Allowed: {string.Join(", ", AllowedProviders)}." }
                });

            var tenantId = tenantContext.CurrentTenantId.Value;
            var tenant = await tenants.FindByIdAsync(new TenantId(tenantId), ct);
            if (tenant is null) return Results.NotFound();

            tenant.SetAiProviderConfig(provider, req.AiEnabled);
            tenant.SetAutonomyConfig(req.AutonomyEnabled, req.AutonomyAllowedActions);
            await tenants.UpdateAsync(tenant, ct);
            cache.Remove(RepositoryTenantAiSettingsProvider.CacheKey(tenantId));

            loggerFactory.CreateLogger("AiSettings").LogInformation(
                "AI settings changed for tenant {TenantId} by user {UserId}: AiEnabled={AiEnabled}, Provider={Provider}, AutonomyEnabled={AutonomyEnabled}, Actions={Actions}",
                tenantId, currentUser.Id.Value, req.AiEnabled, provider ?? "(none)",
                req.AutonomyEnabled, string.Join(',', AiAutonomyActions.Normalize(req.AutonomyAllowedActions)));

            return Results.NoContent();
        });
    }

    private static async Task<IResult?> AuthoriseAsync(
        ICurrentUser currentUser, ITenantContext tenantContext, IPermissionService permissions, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated) return Results.Unauthorized();

        Guid tokenTenant, resolvedTenant;
        try
        {
            tokenTenant = currentUser.TenantId.Value;
            resolvedTenant = tenantContext.CurrentTenantId.Value;
        }
        catch (InvalidOperationException)
        {
            return Results.Unauthorized();
        }

        if (tokenTenant != resolvedTenant)
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        var allowed = await permissions.HasAsync(currentUser.Id, ManagePermission, businessUnitId: null, ct);
        return allowed ? null : Results.StatusCode(StatusCodes.Status403Forbidden);
    }
}

public sealed record UpdateAiSettingsRequest(
    bool AiEnabled,
    string? PreferredProvider,
    bool AutonomyEnabled = false,
    IReadOnlyList<string>? AutonomyAllowedActions = null);

public sealed record AiSettingsResponse(
    bool AiEnabled,
    string? PreferredProvider,
    IReadOnlyList<string> AllowedProviders,
    bool AutonomyEnabled,
    IReadOnlyList<string> AutonomyAllowedActions,
    IReadOnlyList<string> KnownAutonomyActions);
