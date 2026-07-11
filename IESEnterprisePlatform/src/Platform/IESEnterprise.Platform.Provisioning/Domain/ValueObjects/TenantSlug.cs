using System.Text.RegularExpressions;

namespace IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

/// <summary>
/// The URL-safe identifier for a Tenant used in subdomain routing.
/// Format: lowercase letters, digits, and hyphens only. 3–63 characters.
/// Examples: "acme", "beta-group", "gcc-trading-co"
///
/// Immutable after provisioning — cannot be changed without
/// breaking all existing tenant URLs and connections.
/// </summary>
public sealed record TenantSlug
{
    private static readonly Regex ValidPattern =
        new(@"^[a-z0-9][a-z0-9\-]{1,61}[a-z0-9]$", RegexOptions.Compiled);

    // Reserved-slug policy (R1, Subdomain-First Tenant Resolution plan):
    // A tenant must never be able to self-select a slug that collides with a
    // platform-level route. This set is split into two groups — keep the
    // grouping when editing, so the next person can tell which lines are a
    // confirmed requirement vs. a judgment call.
    private static readonly HashSet<string> ReservedSlugs =
    [
        // ── Confirmed: these exact words appear as excluded path segments in
        //    TenantResolutionMiddleware.ExcludedPathPrefixes as of this session
        //    (R0 review). If that list changes, re-diff against this one.
        "health", "alive", "connect", "ops", "api",
        "login", "logout", "account",
        "openapi", "swagger",
        "signin-oidc", "signout-callback-oidc",

        // ── Pre-existing (not tied to a specific excluded path today, but
        //    sensible platform-identity reservations — left as originally
        //    authored, not re-verified against a live route this session).
        "www", "admin", "platform", "auth", "mail", "support", "billing",

        // ── Forward-looking additions (R1 plan's suggestion, not derived from
        //    any live excluded path) — remove this line if not wanted.
        "app", "static", "cdn", "assets",
    ];

    public string Value { get; }

    public TenantSlug(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("TenantSlug cannot be empty.", nameof(value));

        var normalised = value.ToLowerInvariant().Trim();

        if (!ValidPattern.IsMatch(normalised))
            throw new ArgumentException(
                $"TenantSlug '{value}' is invalid. " +
                "Must be 3–63 characters, lowercase letters, digits and hyphens only. " +
                "Cannot start or end with a hyphen.",
                nameof(value));

        if (ReservedSlugs.Contains(normalised))
            throw new ArgumentException(
                $"TenantSlug '{value}' is reserved and cannot be used.",
                nameof(value));

        Value = normalised;
    }

    public override string ToString() => Value;
}