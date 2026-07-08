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

    private static readonly HashSet<string> ReservedSlugs =
    [
        "www", "api", "ops", "admin", "platform", "health",
        "connect", "auth", "mail", "support", "billing"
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
