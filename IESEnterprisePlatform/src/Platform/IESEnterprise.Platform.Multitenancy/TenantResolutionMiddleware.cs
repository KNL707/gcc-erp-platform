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
///
/// PATH EXCLUSION POLICY — only add paths that are genuinely platform-level
/// (no tenant context exists or is needed):
///   EXCLUDED:  /connect/*, /account/*, /api/tenants, /ops, health probes,
///              Blazor infrastructure, OIDC redirects, static assets.
///   NOT EXCLUDED: /api/enterprise, /api/campaigns, /api/crm, /api/sales,
///              /api/ledger — all tenant-scoped; EF query filters require
///              ITenantContext.CurrentTenantId to be resolved.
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
    //   - /api/tenants is platform-level (provisioning) — no tenant context needed
    //
    // DO NOT add tenant-scoped API paths here (/api/enterprise, /api/campaigns,
    // /api/crm, /api/sales, /api/ledger). Those contexts use EF global query
    // filters that read ITenantContext.CurrentTenantId — if resolution is skipped
    // the filter throws InvalidOperationException on first DB access.
    private static readonly HashSet<string> ExcludedPathPrefixes =
    [
        "/",                      // Root path — Aspire health probes, dev pings
        "/health",                // ASP.NET health endpoint
        "/alive",                 // Aspire liveness probe
        "/connect",               // OpenIddict OIDC endpoints (/connect/authorize etc.)
        "/ops",                   // OpsPortal API — not tenant-scoped
        "/api/tenants",           // Provisioning endpoints — platform-level, not tenant-scoped
         "/api/access-requests",  // no TenantId, no EF query filter dependency.
        "/_aspire",               // Aspire dashboard
        "/_blazor",               // Blazor Server SignalR hub
        "/_framework",            // Blazor framework JS bootstrap
        "/_content",              // Blazor component library static assets (Radzen etc.)
        "/signin-oidc",           // OIDC authorization code redirect
        "/signout-callback-oidc", // OIDC logout redirect
        "/login",                 // Login page — accessible before tenant is known
        "/logout",                // Logout — clears session, no tenant needed
        "/account",               // Login/logout pages
        "/workspace",             // Tenant picker page — this middleware redirects here when
                                   // no subdomain/header is present; MUST be excluded or the
                                   // picker page itself triggers another redirect (infinite loop)
        "/favicon.ico",           // Browser auto-request
        "/openapi",               // OpenAPI JSON document (MapOpenApi default)
        "/swagger",               // Swagger UI (if added later)
    ];

    /// <summary>
    /// Initialises the middleware with the next delegate and a logger.
    /// </summary>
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
    public async Task InvokeAsync(
        HttpContext context,
        TenantContext tenantContext,
        ITenantStore tenantStore)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        // ── Fast path: excluded infrastructure routes ─────────────────────────
        if (string.IsNullOrEmpty(path) || IsExcluded(path))
        {
            await _next(context);
            return;
        }

        // ── Attempt slug resolution ───────────────────────────────────────────
        var slug = ResolveSlug(context);

        if (string.IsNullOrWhiteSpace(slug))
        {
            // Distinguish "no subdomain at all" (redirect to the picker R4 built) from
            // "a header/claim attempt was made and still failed" (keep the existing
            // diagnostic 400 — that case is a client/API-integration bug, not an end
            // user who just typed the bare domain, and deserves a real error, not a
            // silent redirect that would hide it).
            var host = context.Request.Host.Host;
            var hasSubdomainAttempt = host.Split('.').Length >= 3;
            var hasHeaderAttempt = context.Request.Headers.ContainsKey("X-Tenant-Slug");

            if (!hasSubdomainAttempt && !hasHeaderAttempt)
            {
                _logger.LogDebug("No subdomain present — redirecting to workspace picker. Host: {Host}", host);
                context.Response.Redirect("/workspace");
                return;
            }

            _logger.LogWarning(
                "Tenant resolution failed — slug found in host/header but did not resolve. Path: {Path}", path);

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

        // P1-11 / N7: an authenticated caller may only use the tenant their token was issued for.
        // The slug can come from the subdomain or the X-Tenant-Slug header, both caller-controlled, so a token
        // for tenant A must never resolve to tenant B. Unauthenticated callers and tokens with no tenant_id
        // claim (platform operators) are not affected by this check.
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

        // Session 7 — Suspended tenants ARE resolvable now (FindBySlugAsync was
        // widened to include them, see SqlServerTenantRepository.cs), specifically
        // so we can tell "doesn't exist" (404, above) apart from "exists but
        // suspended" (403, here). Readonly tenants fall through — they remain
        // fully accessible for reads; only writes are blocked, by
        // TenantReadOnlySaveChangesInterceptor at the DbContext level, not here.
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

        // ── Populate scoped context ───────────────────────────────────────────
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

        return null;
    }

    // Prefix-based exclusion — path starts with any excluded prefix (case-insensitive).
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