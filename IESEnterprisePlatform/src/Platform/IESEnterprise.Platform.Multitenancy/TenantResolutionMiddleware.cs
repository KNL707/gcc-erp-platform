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
/// If resolution fails the middleware returns HTTP 400 for tenant-bearing
/// endpoints. Platform and Blazor infrastructure paths are excluded.
///
/// Registration order in Program.cs:
///   app.UseAuthentication();
///   app.UseTenantResolution();   ← immediately after authentication
///   app.UseAuthorization();
/// </summary>
public sealed class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantResolutionMiddleware> _logger;

    // Paths that bypass tenant resolution
    private static readonly HashSet<string> ExcludedPathPrefixes =
    [
        "/health",
        "/alive",
        "/connect",               // OpenIddict auth endpoints
        "/ops",                   // OpsPortal API
        "/_aspire",               // Aspire dashboard
        "/_blazor",               // Blazor Server SignalR hub
        "/_framework",            // Blazor framework JS
        "/_content",              // Blazor component library assets (Radzen etc.)
        "/signin-oidc",           // OIDC redirect endpoint
        "/signout-callback-oidc",
        "/login",                 // Login page — accessible before tenant resolution
        "/logout",
        "/favicon.ico",
    ];

    /// <summary>
    /// Initialises the middleware with the next delegate and a logger.
    /// </summary>
    /// <param name="next">The next middleware in the ASP.NET Core pipeline.</param>
    /// <param name="logger">The logger for tenant resolution diagnostics.</param>
    public TenantResolutionMiddleware(
        RequestDelegate next,
        ILogger<TenantResolutionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>
    /// Resolves the current tenant from the HTTP request and populates
    /// <see cref="TenantContext"/> before passing control to the next middleware.
    /// Returns HTTP 400 when the tenant slug cannot be resolved.
    /// Returns HTTP 404 when the slug is resolved but the tenant does not exist.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="tenantContext">The scoped tenant context to populate.</param>
    /// <param name="tenantStore">The tenant store used to look up the tenant by slug.</param>
    public async Task InvokeAsync(
        HttpContext context,
        TenantContext tenantContext,
        ITenantStore tenantStore)
    {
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
                "Ensure you are accessing a valid tenant subdomain or pass X-Tenant-Slug header.");
            return;
        }

        var tenant = await tenantStore.FindBySlugAsync(slug, context.RequestAborted);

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
        // Priority 1: Subdomain (production)
        var host = context.Request.Host.Host;
        var parts = host.Split('.');
        if (parts.Length >= 3)
            return parts[0].ToLowerInvariant();

        // Priority 2: X-Tenant-Slug header (dev, API clients, integration tests)
        if (context.Request.Headers.TryGetValue("X-Tenant-Slug", out var headerSlug))
            return headerSlug.ToString().ToLowerInvariant().Trim();

        // Priority 3: JWT claim (post-authentication)
        var claim = context.User.FindFirst("tenant_slug");
        if (claim is not null)
            return claim.Value.ToLowerInvariant().Trim();

        return null;
    }

    private static bool IsExcluded(string path) =>
        ExcludedPathPrefixes.Any(prefix =>
            path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}