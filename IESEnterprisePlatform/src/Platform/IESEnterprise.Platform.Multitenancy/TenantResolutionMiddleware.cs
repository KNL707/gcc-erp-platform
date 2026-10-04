using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Resolves the current tenant for the request and populates <see cref="TenantContext"/>.
///
/// SEC-0 changes (vs previous version):
///  1. A validated bearer token is authenticated HERE (the default auth scheme is Cookie, so
///     bearer callers were anonymous at this point). Its tenant_slug claim is authoritative:
///     if the subdomain/X-Tenant-Slug header names a DIFFERENT tenant, the request is rejected (403).
///  2. Requests whose tenant came only from an untrusted source (header/subdomain, no authenticated
///     principal) are flagged HttpContext.Items[TenantVerifiedItemKey] = false so the rate limiter
///     cannot be used to exhaust another tenant's quota.
///  3. Path exclusions are segment-safe ("/ops" no longer excludes "/opsXYZ").
///  4. Subdomain parsing uses configured base domains (Tenancy:BaseDomains) and ignores IP addresses.
///     If BaseDomains is not configured it falls back to the legacy "3+ labels" rule (minus IPs).
///  5. /api/* requests that cannot be resolved get a JSON-friendly 400, never an HTML redirect.
/// </summary>
public sealed class TenantResolutionMiddleware
{
    /// <summary>
    /// <c>HttpContext.Items</c> key holding a bool: true when the tenant was established or
    /// confirmed by a validated token, false when it came only from the host/header.
    /// </summary>
    public const string TenantVerifiedItemKey = "ies.tenant.verified";

    // Scheme name of OpenIddict.Validation.AspNetCore (string literal avoids a package reference here).
    private const string BearerValidationScheme = "OpenIddict.Validation.AspNetCore";

    // Exact-match paths.
    private static readonly string[] ExcludedExact = ["/", "/favicon.ico"];

    // Segment-prefix paths: "/x" matches "/x" and "/x/..." but NOT "/xyz".
    private static readonly string[] ExcludedSegments =
    [
        "/health", "/alive", "/connect", "/.well-known", "/ops",
        "/api/tenants", "/api/access-requests", "/api/whatsapp/webhook",
        "/_aspire", "/_blazor", "/_framework", "/_content",
        "/signin-oidc", "/signout-callback-oidc",
        "/login", "/logout", "/account", "/workspace",
        "/openapi", "/swagger",
        // TODO(verify route): add "/track" if the email-open pixel lives there (anonymous, no slug header).
    ];

    private static readonly HashSet<string> ReservedLabels = new(StringComparer.OrdinalIgnoreCase) { "www" };

    private readonly RequestDelegate _next;
    private readonly ILogger<TenantResolutionMiddleware> _logger;
    private readonly string[] _baseDomains;

    /// <summary>
    /// Initialises the middleware with the next delegate, a logger and configuration
    /// (reads <c>Tenancy:BaseDomains</c>).
    /// </summary>
    public TenantResolutionMiddleware(
        RequestDelegate next,
        ILogger<TenantResolutionMiddleware> logger,
        IConfiguration configuration)
    {
        _next = next;
        _logger = logger;
        _baseDomains = (configuration.GetSection("Tenancy:BaseDomains").Get<string[]>() ?? [])
            .Select(d => d.Trim().TrimStart('.').ToLowerInvariant())
            .Where(d => d.Length > 0)
            .ToArray();

        if (_baseDomains.Length == 0)
            _logger.LogWarning(
                "Tenancy:BaseDomains is not configured; using legacy '3+ host labels' subdomain rule. " +
                "Configure it (e.g. [\"iesstrategy.com\"]) before production.");
    }

    /// <summary>
    /// Resolves the tenant (token first, then host/header), rejects token/request tenant
    /// mismatches, applies status gates, and populates <see cref="TenantContext"/>.
    /// </summary>
    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext, ITenantStore tenantStore)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        if (string.IsNullOrEmpty(path) || IsExcluded(path))
        {
            await _next(context);
            return;
        }

        // ── 1. Establish the authenticated principal (cookie already done; add bearer) ──────────
        var authHeader = context.Request.Headers.Authorization.ToString();
        if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            && context.User.Identity?.IsAuthenticated != true)
        {
            var result = await context.AuthenticateAsync(BearerValidationScheme);
            if (result.Succeeded && result.Principal is not null)
                context.User = result.Principal;
        }

        var isAuthenticated = context.User.Identity?.IsAuthenticated == true;
        var tokenSlug = isAuthenticated ? Normalize(context.User.FindFirst("tenant_slug")?.Value) : null;

        // ── 2. Requested slug (subdomain, then header) ─────────────────────────────────────────
        var hostSlug = SlugFromHost(context.Request.Host.Host);
        var headerSlug = context.Request.Headers.TryGetValue("X-Tenant-Slug", out var h)
            ? Normalize(h.ToString())
            : null;
        var requestedSlug = hostSlug ?? headerSlug;

        // ── 3. Token vs request must agree ─────────────────────────────────────────────────────
        if (tokenSlug is not null && requestedSlug is not null
            && !string.Equals(tokenSlug, requestedSlug, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "Tenant mismatch: token tenant '{TokenSlug}' vs requested '{RequestedSlug}'. Path: {Path}",
                tokenSlug, requestedSlug, path);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Token tenant does not match the requested tenant.");
            return;
        }

        var slug = tokenSlug ?? requestedSlug;
        var verified = tokenSlug is not null;   // slug came from (or was confirmed by) a validated token
        context.Items[TenantVerifiedItemKey] = verified;

        if (string.IsNullOrWhiteSpace(slug))
        {
            var isApi = path.StartsWith("/api", StringComparison.OrdinalIgnoreCase);
            if (!isApi && !context.Request.Headers.ContainsKey("X-Tenant-Slug"))
            {
                _logger.LogDebug("No tenant in host/token — redirecting to workspace picker. Host: {Host}",
                    context.Request.Host.Host);
                context.Response.Redirect("/workspace");
                return;
            }

            _logger.LogWarning("Tenant resolution failed. Path: {Path}", path);
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync(
                "Tenant could not be resolved. Use a tenant subdomain, a tenant-bound token, or X-Tenant-Slug.");
            return;
        }

        // ── 4. Lookup + status gates (unchanged semantics) ─────────────────────────────────────
        var tenant = await tenantStore.FindBySlugAsync(slug, context.RequestAborted);
        if (tenant is null)
        {
            _logger.LogWarning("Tenant resolution failed — slug '{Slug}' not found.", slug);
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsync($"Tenant '{slug}' does not exist or is not active.");
            return;
        }

        if (tenant.Status == TenantSummaryStatus.Suspended)
        {
            _logger.LogWarning("Tenant '{Slug}' is suspended.", slug);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync($"Tenant '{slug}' is suspended.");
            return;
        }

        if (tenant.Status == TenantSummaryStatus.Provisioning)
        {
            _logger.LogInformation("Tenant '{Slug}' is still provisioning.", slug);
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsync($"Tenant '{slug}' is being provisioned. Please try again shortly.");
            return;
        }

        // Token tenant_id (if present) must match the resolved tenant as well as the slug.
        var tokenTenantId = isAuthenticated ? context.User.FindFirst("tenant_id")?.Value : null;
        if (tokenTenantId is not null
            && Guid.TryParse(tokenTenantId, out var tid)
            && tid != tenant.TenantId.Value)
        {
            _logger.LogWarning("Token tenant_id {TokenTid} does not match resolved tenant {Resolved}.",
                tid, tenant.TenantId);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Token tenant does not match the requested tenant.");
            return;
        }

        tenantContext.Resolve(tenant.TenantId, tenant.Slug);
        _logger.LogDebug("Tenant resolved: {Slug} ({TenantId}) verified={Verified}",
            tenant.Slug, tenant.TenantId, verified);

        await _next(context);
    }

    private string? SlugFromHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host) || IPAddress.TryParse(host, out _))
            return null;

        host = host.ToLowerInvariant();

        if (_baseDomains.Length > 0)
        {
            foreach (var bd in _baseDomains)
            {
                var suffix = "." + bd;
                if (!host.EndsWith(suffix, StringComparison.Ordinal)) continue;
                var sub = host[..^suffix.Length];
                if (sub.Length == 0 || sub.Contains('.') || ReservedLabels.Contains(sub)) return null;
                return sub;
            }
            return null;
        }

        var parts = host.Split('.');
        return parts.Length >= 3 && !ReservedLabels.Contains(parts[0]) ? parts[0] : null;
    }

    private static string? Normalize(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim().ToLowerInvariant();

    private static bool IsExcluded(string path)
    {
        foreach (var p in ExcludedExact)
            if (path.Equals(p, StringComparison.OrdinalIgnoreCase)) return true;

        foreach (var p in ExcludedSegments)
            if (path.Equals(p, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(p + "/", StringComparison.OrdinalIgnoreCase))
                return true;

        return false;
    }
}