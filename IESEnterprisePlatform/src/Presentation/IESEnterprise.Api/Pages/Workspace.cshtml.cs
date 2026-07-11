using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IESEnterprise.Api.Pages;
// MOVED from IESEnterprise.Web.Components.Pages — this page must live in the Api
// project because TenantResolutionMiddleware (which redirects here) runs in the
// Api's pipeline, and Redirect("/workspace") is a relative path resolved against
// the Api's own host. It cannot reach a page hosted in the separate Web process.

/// <summary>
/// Session R4 (MVP slice) — bare-domain workspace landing page.
///
/// Reached when no subdomain resolves at all (e.g. https://iesstrategy.com/workspace).
/// Session R3 will wire TenantResolutionMiddleware's "no subdomain present" branch to
/// redirect here instead of returning a raw 400 — until R3 ships, this page is only
/// reachable by navigating to it directly.
///
/// Deliberately a standalone Razor Page, not a Blazor component:
/// - It must work with zero tenant context resolved, so it cannot depend on
///   TenantAwareComponentBase, ICurrentUserContext, or any BU/tenant cascade.
/// - It follows the same precedent already established by LoginPageModel (/login) —
///   a plain PageModel that sits outside Routes.razor's <AuthorizeRouteView>, so the
///   global [Authorize] in _Imports.razor never applies to it. No auth cookie exists
///   at this point in the flow, by definition.
///
/// MVP scope only, per the R4 session plan:
/// - No directory lookup, no ApiClient call, no server round-trip to check whether the
///   slug actually belongs to a real tenant. Redirecting to an unknown-but-well-formed
///   slug is fine — TenantResolutionMiddleware's existing "subdomain present but no
///   matching tenant" 404 path already handles that correctly downstream.
/// - "Find it by email" is a disabled placeholder pending Session R2's
///   FindWorkspacesForEmailQuery. Do not wire it to anything until R2 ships — an early
///   wiring attempt here is exactly the kind of duplicate/parallel lookup mechanism
///   Session R0 found (and flagged as a problem) between the password-grant and
///   external-SSO login paths.
/// </summary>
[IgnoreAntiforgeryToken] // consistent with LoginPageModel — no session/cookie exists yet at this point
public sealed class WorkspaceModel : PageModel
{
    // Mirrors the reserved-word blocklist planned for Session R1's TenantSlug VO.
    //
    // THIS COPY IS UI-LAYER ONLY, FOR FAST/FRIENDLY FEEDBACK. It is NOT the source of
    // truth — R1 owns the authoritative list server-side at tenant creation. If R1's
    // list changes, update this one to match, or this page will silently drift out of
    // sync with what CreateTenantHandler actually rejects (the same class of drift R0
    // found between OpenIddictEndpoints.cs and Login.cshtml.cs's claims-building code —
    // don't reintroduce that pattern here).
    private static readonly HashSet<string> ReservedSlugs = new(StringComparer.OrdinalIgnoreCase)
    {
        "www", "api", "app", "admin", "ops", "static", "cdn", "mail",
        "login", "logout", "account", "connect", "health", "alive",
        "assets", "openapi", "swagger", "workspace"
    };

    // DNS label rules: lowercase alphanumeric + hyphen, 1–63 chars, no leading/trailing hyphen.
    private static readonly Regex DnsLabelPattern =
        new(@"^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.Compiled);

    public WorkspaceModel(IConfiguration configuration)
    {
        // Single read, exposed once, reused by both OnPost() and the view — avoids the
        // markup and the redirect target ever disagreeing with each other.
        DisplayBaseDomain = configuration["Tenancy:BaseDomain"] ?? "iesstrategy.com";

        // The picker itself lives in the Api project, but the actual Blazor UI the
        // user needs to land on is IESEnterprise.Web — a separate process on a
        // separate port. Reusing Request.Host.Port (the OLD behaviour) silently sent
        // people back to the Api's own port whenever /workspace was reached via Api
        // directly, producing a 404 with no indication anything was wrong. Resolved
        // the same way as rule 5.17 (Aspire Inter-Service URL Injection) resolves the
        // API's own base URL elsewhere in this codebase — read the Aspire-injected
        // service-discovery env vars for "web" rather than guessing from the current
        // request.
        var webUrl =
            configuration["services__web__https__0"]
            ?? configuration["services__web__http__0"]
            ?? "https://localhost:7111";

        var parsed = Uri.TryCreate(webUrl, UriKind.Absolute, out var uri) ? uri : null;
        WebScheme = parsed?.Scheme ?? "https";
        WebPort = parsed?.IsDefaultPort == false ? parsed.Port : null;
    }

    private string WebScheme { get; }
    private int? WebPort { get; }

    [BindProperty]
    public string? WorkspaceSlug { get; set; }

    public string? ErrorMessage { get; private set; }

    public string DisplayBaseDomain { get; }

    public void OnGet()
    {
    }

    public IActionResult OnPost()
    {
        var slug = (WorkspaceSlug ?? string.Empty).Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(slug))
        {
            ErrorMessage = "Enter your workspace address to continue.";
            return Page();
        }

        if (!DnsLabelPattern.IsMatch(slug))
        {
            ErrorMessage = "Workspace addresses can only contain lowercase letters, numbers, and " +
                            "hyphens, and can't start or end with a hyphen.";
            return Page();
        }

        if (ReservedSlugs.Contains(slug))
        {
            ErrorMessage = $"\"{slug}\" is a reserved name and can't be used as a workspace address.";
            return Page();
        }

        var scheme = WebScheme;
        var host = $"{slug}.{DisplayBaseDomain}";

        // Preserve a non-default port — local/dev convenience only. Production is
        // always default-port https behind the load balancer / Aspire.
        if (WebPort is int port &&
            !((scheme == "https" && port == 443) || (scheme == "http" && port == 80)))
        {
            host += $":{port}";
        }

        return Redirect($"{scheme}://{host}/");
    }
}