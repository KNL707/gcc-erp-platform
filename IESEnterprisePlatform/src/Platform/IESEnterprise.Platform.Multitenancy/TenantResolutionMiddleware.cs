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

    // Paths that bypass tenant resolution entirely.
    // Checked as prefixes (case-insensitive) — any path that STARTS WITH one
    // of these values is passed through without attempting slug resolution.
    //
    // Rules for adding entries:
    //   - OpenIddict auth flow paths must be here (/connect/*)
    //   - All Blazor infrastructure paths must be here (_blazor, _framework, _content)
    //   - Aspire health endpoints must be here (/health, /alive)
    //   - The root path "/" must be here — Aspire pings and health probes use it
    //   - OpenAPI / Swagger UI paths must be here
    private static readonly HashSet<string> ExcludedPathPrefixes =
    [
        "/",                      // Root path — Aspire health probes, dev pings
        "/health",                // ASP.NET health endpoint
        "/alive",                 // Aspire liveness probe
        "/connect",               // OpenIddict OIDC endpoints (/connect/authorize etc.)
        "/ops",                   // OpsPortal API — not tenant-scoped
        "/api/tenants",           // Provisioning endpoints — platform-level, not tenant-scoped
        "/api/enterprise",        // Enterprise structure endpoints — resolved via command TenantId param
        "/_aspire",               // Aspire dashboard
        "/_blazor",               // Blazor Server SignalR hub
        "/_framework",            // Blazor framework JS bootstrap
        "/_content",              // Blazor component library static assets (Radzen etc.)
        "/signin-oidc",           // OIDC authorization code redirect
        "/signout-callback-oidc", // OIDC logout redirect
        "/login",                 // Login page — accessible before tenant is known
        "/logout",                // Logout — clears session, no tenant needed
        "/account",
        "/favicon.ico",           // Browser auto-request
        "/openapi",               // OpenAPI JSON document (MapOpenApi default)
        "/swagger",               // Swagger UI (if added later)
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
    /// Returns HTTP 400 when the tenant slug cannot be resolved for a
    /// tenant-bearing endpoint.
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

        // ── Fast path: excluded infrastructure routes ─────────────────────────
        // Empty path (e.g. raw TCP health checks) and all registered prefixes
        // bypass tenant resolution and pass straight through the pipeline.
        if (string.IsNullOrEmpty(path) || IsExcluded(path))
        {
            await _next(context);
            return;
        }

        // ── Attempt slug resolution ───────────────────────────────────────────
        var slug = ResolveSlug(context);

        if (string.IsNullOrWhiteSpace(slug))
        {
            _logger.LogWarning(
                "Tenant resolution failed — no slug found. Path: {Path}", path);

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync(
                "Tenant could not be resolved. " +
                "Ensure you are accessing a valid tenant subdomain or pass the X-Tenant-Slug header.");
            return;
        }

        // ── Tenant lookup ─────────────────────────────────────────────────────
        var tenant = await tenantStore.FindBySlugAsync(slug, context.RequestAborted);

        if (tenant is null)
        {
            _logger.LogWarning(
                "Tenant resolution failed — slug '{Slug}' not found in store.", slug);

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsync(
                $"Tenant '{slug}' does not exist or is not active.");
            return;
        }

        // ── Populate scoped context ───────────────────────────────────────────
        tenantContext.Resolve(tenant.TenantId, tenant.Slug);

        _logger.LogDebug(
            "Tenant resolved: {Slug} ({TenantId})", tenant.Slug, tenant.TenantId);

        await _next(context);
    }

    private static string? ResolveSlug(HttpContext context)
    {
        // Priority 1: Subdomain (production routing)
        // acme.ies-enterprise.com → parts = ["acme", "ies-enterprise", "com"] → "acme"
        var host = context.Request.Host.Host;
        var parts = host.Split('.');
        if (parts.Length >= 3)
            return parts[0].ToLowerInvariant();

        // Priority 2: X-Tenant-Slug header (dev, API clients, integration tests)
        if (context.Request.Headers.TryGetValue("X-Tenant-Slug", out var headerSlug)
            && !string.IsNullOrWhiteSpace(headerSlug))
            return headerSlug.ToString().ToLowerInvariant().Trim();

        // Priority 3: JWT claim "tenant_slug" (available post-authentication)
        var claim = context.User.FindFirst("tenant_slug");
        if (claim is not null && !string.IsNullOrWhiteSpace(claim.Value))
            return claim.Value.ToLowerInvariant().Trim();

        return null;
    }

    // Prefix-based exclusion — path starts with any excluded prefix (case-insensitive).
    // The "/" entry in ExcludedPathPrefixes means ALL paths match it, which would
    // exclude everything. We therefore check for exact "/" match separately and use
    // StartsWith only for the other prefixes.
    private static bool IsExcluded(string path)
    {
        // Exact root match
        if (path == "/")
            return true;

        // Prefix match for all other excluded paths
        foreach (var prefix in ExcludedPathPrefixes)
        {
            if (prefix == "/")
                continue; // handled above — skip to avoid matching everything

            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}