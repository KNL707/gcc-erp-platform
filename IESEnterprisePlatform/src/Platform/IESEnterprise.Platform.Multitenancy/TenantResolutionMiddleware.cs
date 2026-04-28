using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// ASP.NET Core middleware that resolves the current Tenant from the
/// incoming HTTP request and populates ITenantContext for the request scope.
///
/// Resolution order:
///   1. Subdomain slug: acme.ies-enterprise.com → "acme"
///   2. X-Tenant-Slug header (for API clients and integration tests)
///   3. JWT claim "tenant_slug" (resolved downstream by auth middleware)
///
/// If resolution fails, the middleware returns HTTP 400 (Bad Request)
/// for tenant-bearing endpoints. Platform/ops endpoints are excluded
/// via the TenantResolutionOptions.ExcludedPaths configuration.
///
/// Registration order in Program.cs:
///   app.UseAuthentication();
///   app.UseTenantResolution();   ← immediately after authentication
///   app.UseAuthorization();
/// </summary>
public sealed class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ITenantStore _tenantStore;
    private readonly ILogger<TenantResolutionMiddleware> _logger;

    // Paths that bypass tenant resolution (ops portal, health checks, auth endpoints)
    private static readonly HashSet<string> ExcludedPathPrefixes =
    [
        "/health",
        "/alive",
        "/connect",       // OpenIddict auth endpoints
        "/ops",           // OpsPortal API
        "/_aspire",       // Aspire dashboard
    ];

    /// <summary>Initialises the middleware.</summary>
    public TenantResolutionMiddleware(
        RequestDelegate next,
        ITenantStore tenantStore,
        ILogger<TenantResolutionMiddleware> logger)
    {
        _next        = next;
        _tenantStore = tenantStore;
        _logger      = logger;
    }

    /// <summary>Invokes the middleware for each HTTP request.</summary>
    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext)
    {
        // Skip tenant resolution for excluded paths
        var path = context.Request.Path.Value ?? string.Empty;
        if (IsExcluded(path))
        {
            await _next(context);
            return;
        }

        var slug = ResolveSlug(context);

        if (string.IsNullOrWhiteSpace(slug))
        {
            _logger.LogWarning(
                "Tenant resolution failed — no slug found. Path: {Path}", path);

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync(
                "Tenant could not be resolved. " +
                "Ensure you are accessing a valid tenant subdomain.");
            return;
        }

        var tenant = await _tenantStore.FindBySlugAsync(slug, context.RequestAborted);

        if (tenant is null)
        {
            _logger.LogWarning(
                "Tenant resolution failed — slug '{Slug}' not found.", slug);

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsync(
                $"Tenant '{slug}' does not exist or is not active.");
            return;
        }

        tenantContext.Resolve(tenant.TenantId, tenant.Slug);

        _logger.LogDebug(
            "Tenant resolved: {Slug} ({TenantId})", tenant.Slug, tenant.TenantId);

        await _next(context);
    }

    private static string? ResolveSlug(HttpContext context)
    {
        // Priority 1: Subdomain (production mode)
        // acme.ies-enterprise.com → "acme"
        var host = context.Request.Host.Host;
        var parts = host.Split('.');
        if (parts.Length >= 3)
            return parts[0].ToLowerInvariant();

        // Priority 2: X-Tenant-Slug header (API clients, integration tests)
        if (context.Request.Headers.TryGetValue("X-Tenant-Slug", out var headerSlug))
            return headerSlug.ToString().ToLowerInvariant().Trim();

        // Priority 3: JWT claim (resolved by OpenIddict, available post-authentication)
        var claim = context.User.FindFirst("tenant_slug");
        if (claim is not null)
            return claim.Value.ToLowerInvariant().Trim();

        return null;
    }

    private static bool IsExcluded(string path) =>
        ExcludedPathPrefixes.Any(prefix =>
            path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
