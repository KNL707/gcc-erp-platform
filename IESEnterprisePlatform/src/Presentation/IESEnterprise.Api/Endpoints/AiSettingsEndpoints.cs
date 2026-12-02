using IESEnterprise.Api.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P1-04: tenant AI settings (kill switch + preferred provider). Gated by the new
/// "AiSettings:Manage" permission. Until now nothing could change these values.
///
/// Decision (Ollama-only): the only accepted provider preference is "Ollama" (or none). Revisit when an
/// external provider is allowed.
/// </summary>
public static class AiSettingsEndpoints
{
    public const string ManagePermission = "AiSettings:Manage";
    private static readonly string[] AllowedProviders = ["Ollama"];

    public static void MapAiSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        // Same routing posture as the other AI groups (Phase 1 rule 5.23): authentication and
        // authorisation are enforced explicitly in each handler.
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
                : Results.Ok(new AiSettingsResponse(tenant.AiEnabled, tenant.PreferredAiProvider, AllowedProviders));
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
            await tenants.UpdateAsync(tenant, ct);
            cache.Remove(RepositoryTenantAiSettingsProvider.CacheKey(tenantId));

            loggerFactory.CreateLogger("AiSettings").LogInformation(
                "AI settings changed for tenant {TenantId} by user {UserId}: AiEnabled={AiEnabled}, Provider={Provider}",
                tenantId, currentUser.Id.Value, req.AiEnabled, provider ?? "(none)");

            return Results.NoContent();
        });
    }

    /// <summary>Returns a failure result, or null when the caller may proceed.</summary>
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

        // Tenant-wide setting, so no business-unit scope.
        var allowed = await permissions.HasAsync(currentUser.Id, ManagePermission, businessUnitId: null, ct);
        return allowed ? null : Results.StatusCode(StatusCodes.Status403Forbidden);
    }
}

public sealed record UpdateAiSettingsRequest(bool AiEnabled, string? PreferredProvider);
public sealed record AiSettingsResponse(bool AiEnabled, string? PreferredProvider, IReadOnlyList<string> AllowedProviders);
