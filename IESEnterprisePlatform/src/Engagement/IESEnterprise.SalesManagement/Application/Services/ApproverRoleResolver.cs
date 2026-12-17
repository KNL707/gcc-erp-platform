using System.Security.Claims;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// Discount-authority role ladder (SLS-04). Keep hierarchy in one place.
/// </summary>
internal static class DiscountAuthority
{
    internal const string SalesRep = "SalesRepresentative";
    internal const string SalesManager = "Sales Manager / Director";
    internal const string RevenueOps = "Financial Controller";
    internal const string Executive = "EnterpriseAdministrator";

    /// <summary>Lowest → highest authority.</summary>
    internal static readonly string[] RoleHierarchy =
    [
        SalesRep,
        SalesManager,
        RevenueOps,
        Executive
    ];

    internal static string RequiredRoleForDiscount(decimal maxDiscountPercent) =>
        maxDiscountPercent switch
        {
            <= 10m => SalesRep,
            <= 25m => SalesManager,
            <= 40m => RevenueOps,
            _ => Executive
        };

    /// <summary>
    /// Index in <see cref="RoleHierarchy"/>, or -1 if not recognised.
    /// Ignores case/spaces; maps common seeded role names to the ladder.
    /// </summary>
    internal static int IndexOfRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return -1;

        var normalized = Normalize(role);

        // Explicit aliases (seeded / UI display names → ladder rung)
        if (IsAdminAlias(normalized))
            return RoleHierarchy.Length - 1; // Executive

        if (IsAlias(normalized, "SalesManager/Director", "SalesManager", "SalesDirector"))
            return Array.FindIndex(RoleHierarchy, r => Normalize(r) == Normalize(SalesManager));

        if (IsAlias(normalized, "SalesRepresentative", "SalesRep"))
            return Array.FindIndex(RoleHierarchy, r => Normalize(r) == Normalize(SalesRep));

        if (IsAlias(normalized, "FinancialController", "RevenueOps", "CFO", "ChiefFinancialOfficer(CFO)"))
            return Array.FindIndex(RoleHierarchy, r => Normalize(r) == Normalize(RevenueOps));

        for (var i = 0; i < RoleHierarchy.Length; i++)
        {
            if (string.Equals(Normalize(RoleHierarchy[i]), normalized, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// UI label "IES Administrator", seeded "Tenant / Platform Admin", etc.
    /// Normalize strips spaces so "IES Administrator" → "IESAdministrator".
    /// </summary>
    internal static bool IsAdminAlias(string normalized) =>
        IsAlias(normalized,
            "Tenant/PlatformAdmin",
            "TenantPlatformAdmin",
            "TenantAdministrator",
            "TenantAdmin",
            "PlatformAdministrator",
            "PlatformAdmin",
            "IESAdministrator",
            "EnterpriseAdministrator",
            "Administrator",
            "Admin");

    private static string Normalize(string role) =>
        role.Replace(" ", string.Empty)
            .Replace("_", string.Empty)
            .Replace("-", string.Empty);

    private static bool IsAlias(string normalized, params string[] aliases) =>
        aliases.Any(a => string.Equals(Normalize(a), normalized, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Resolves the caller's effective approver role from JWT role claims.
/// </summary>
public static class ApproverRoleResolver
{
    private static readonly string[] KnownRoleClaimTypes =
    [
        "role",
        "roles",
        ClaimTypes.Role,
        "http://schemas.microsoft.com/ws/2008/06/identity/claims/role",
        OpenIddict.Abstractions.OpenIddictConstants.Claims.Role,
    ];

    public static string ResolveHighestApproverRole(IEnumerable<string> roleClaims)
    {
        var best = -1;
        foreach (var claim in roleClaims)
        {
            var index = DiscountAuthority.IndexOfRole(claim);
            if (index > best) best = index;
        }

        return best >= 0 ? DiscountAuthority.RoleHierarchy[best] : string.Empty;
    }

    /// <summary>
    /// Collects role claims from common JWT claim types; falls back to permissions
    /// when the access token carries *:* or Quote:Approve but no mapped role string.
    /// </summary>
    public static string ResolveFromPrincipal(ClaimsPrincipal? user)
    {
        if (user is null) return string.Empty;

        var roles = new List<string>();

        foreach (var type in KnownRoleClaimTypes)
        {
            foreach (var c in user.FindAll(type))
            {
                if (string.IsNullOrWhiteSpace(c.Value)) continue;
                // Some issuers put comma-separated roles in one claim.
                foreach (var part in c.Value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    roles.Add(part);
            }
        }

        // Catch any other claim type that looks like a role (defensive).
        foreach (var c in user.Claims)
        {
            if (c.Type.Contains("role", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(c.Value))
            {
                foreach (var part in c.Value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    roles.Add(part);
            }
        }

        var resolved = ResolveHighestApproverRole(roles);
        if (!string.IsNullOrEmpty(resolved))
            return resolved;

        // Fallback: permission claim used by BlazorCurrentUserContext (comma-separated).
        // Tenant operators often have *:* without a ladder role name in the access token.
        var permissions = user.FindFirst("permissions")?.Value
            ?? user.FindFirst("permission")?.Value
            ?? string.Empty;

        if (permissions.Contains("*:*", StringComparison.OrdinalIgnoreCase)
            || permissions.Contains("Quote:Approve", StringComparison.OrdinalIgnoreCase)
            || permissions.Contains("Quote:*", StringComparison.OrdinalIgnoreCase))
        {
            return DiscountAuthority.Executive;
        }

        return string.Empty;
    }
}
