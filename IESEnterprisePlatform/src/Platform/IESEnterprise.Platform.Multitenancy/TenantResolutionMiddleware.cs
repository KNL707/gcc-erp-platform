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
///   4. Public path segment: /api/public/t/{slug}/... (SLS-10d buyer links)
///
/// If resolution fails the middleware returns HTTP 400 for tenant-bearing
/// endpoints. Platform and Blazor infrastructure paths are excluded.
///
/// Registration order in Program.cs:
///   app.UseAuthentication();
///   app.UseTenantResolution();   ← immediately after authentication
///   app.UseAuthorization();
///
/// PATH EXCLUSION POLICY — only add paths that are genuinely platform-level
/// (no tenant context exists or is needed):
///   EXCLUDED:  /connect/*, /account/*, /api/tenants, /ops, health probes,
///              Blazor infrastructure, OIDC redirects, static assets.
///   NOT EXCLUDED: /api/enterprise, /api/campaigns, /api/crm, /api/sales,
///              /api/ledger, /api/public — tenant-scoped; EF / RLS need
///              ITenantContext.CurrentTenantId resolved.
/// </summary>
public sealed class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantResolutionMiddleware> _logger;

    private static readonly HashSet<string> ExcludedPathPrefixes =
    [
        "/",
        "/health",
        "/alive",
        "/connect",
        "/ops",
        "/api/tenants",
         "/api/access-requests",
        "/_aspire",
        "/_blazor",
        "/_framework",
        "/_content",
        "/signin-oidc",
        "/signout-callback-oidc",
        "/login",
        "/logout",
        "/account",
        "/workspace",
        "/favicon.ico",
        "/openapi",
        "/swagger",
    ];

    public TenantResolutionMiddleware(
        RequestDelegate next,
        ILogger<TenantResolutionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        TenantContext tenantContext,
        ITenantStore tenantStore)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        if (string.IsNullOrEmpty(path) || IsExcluded(path))
        {
            await _next(context);
            return;
        }

        var slug = ResolveSlug(context);

        if (string.IsNullOrWhiteSpace(slug))
        {
            var host = context.Request.Host.Host;
            var hasSubdomainAttempt = host.Split('.').Length >= 3;
            var hasHeaderAttempt = context.Request.Headers.ContainsKey("X-Tenant-Slug");
            var hasPublicPathAttempt = TryGetPublicPathSlug(path) is not null;

            if (!hasSubdomainAttempt && !hasHeaderAttempt && !hasPublicPathAttempt)
            {
                _logger.LogDebug("No subdomain present — redirecting to workspace picker. Host: {Host}", host);
                context.Response.Redirect("/workspace");
                return;
            }

            _logger.LogWarning(
                "Tenant resolution failed — slug found in host/header/path but did not resolve. Path: {Path}", path);

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync(
                "Tenant could not be resolved. " +
                "Ensure you are accessing a valid tenant subdomain, pass X-Tenant-Slug, " +
                "or use /api/public/t/{tenantSlug}/...");
            return;
        }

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

        var tokenTenantClaim = context.User?.FindFirst("tenant_id")?.Value;
        if (context.User?.Identity?.IsAuthenticated == true
            && Guid.TryParse(tokenTenantClaim, out var tokenTenantId)
            && tokenTenantId != Guid.Empty
            && tokenTenantId != tenant.TenantId.Value)
        {
            _logger.LogWarning(
                "Tenant mismatch blocked — token tenant {TokenTenant} differs from resolved tenant '{Slug}' ({ResolvedTenant}).",
                tokenTenantId, tenant.Slug, tenant.TenantId.Value);

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("The access token does not belong to this tenant.");
            return;
        }

        if (tenant.Status == TenantSummaryStatus.Suspended)
        {
            _logger.LogWarning(
                "Tenant resolution blocked — slug '{Slug}' is suspended.", slug);

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync(
                $"Tenant '{slug}' is suspended.");
            return;
        }

        if (tenant.Status == TenantSummaryStatus.Provisioning)
        {
            _logger.LogInformation(
                "Tenant resolution blocked — slug '{Slug}' is still provisioning.", slug);

            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsync(
                $"Tenant '{slug}' is being provisioned. Please try again shortly.");
            return;
        }

        tenantContext.Resolve(tenant.TenantId, tenant.Slug);

        _logger.LogDebug(
            "Tenant resolved: {Slug} ({TenantId})", tenant.Slug, tenant.TenantId);

        await _next(context);
    }

    private static string? ResolveSlug(HttpContext context)
    {
        // Priority 1: Subdomain (production routing)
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

        // Priority 4: public buyer path /api/public/t/{slug}/... (SLS-10d)
        var path = context.Request.Path.Value ?? string.Empty;
        var publicSlug = TryGetPublicPathSlug(path);
        if (publicSlug is not null)
            return publicSlug;

        return null;
    }

    /// <summary>
    /// Matches /api/public/t/{tenantSlug}/... (case-insensitive). Returns slug or null.
    /// </summary>
    internal static string? TryGetPublicPathSlug(string path)
    {
        const string prefix = "/api/public/t/";
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var rest = path[prefix.Length..];
        if (rest.Length == 0)
            return null;

        var slash = rest.IndexOf('/');
        var slug = slash < 0 ? rest : rest[..slash];
        if (string.IsNullOrWhiteSpace(slug))
            return null;

        return slug.ToLowerInvariant().Trim();
    }

    private static bool IsExcluded(string path)
    {
        if (path == "/")
            return true;

        foreach (var prefix in ExcludedPathPrefixes)
        {
            if (prefix == "/")
                continue;

            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
