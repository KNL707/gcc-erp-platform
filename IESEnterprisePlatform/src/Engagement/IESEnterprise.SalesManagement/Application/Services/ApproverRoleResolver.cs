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

        // Explicit aliases (seeded SystemRoleSeeder names → ladder rung)
        if (IsAlias(normalized, "Tenant/PlatformAdmin", "TenantPlatformAdmin",
                "IESAdministrator", "PlatformAdmin", "Administrator"))
            return IndexOfRole(Executive);

        if (IsAlias(normalized, "SalesManager/Director", "SalesManager", "SalesDirector"))
            return Array.FindIndex(RoleHierarchy, r => Normalize(r) == Normalize(SalesManager));

        if (IsAlias(normalized, "SalesRepresentative", "SalesRep", "Sales Representative".Replace(" ", "")))
            return Array.FindIndex(RoleHierarchy, r => Normalize(r) == Normalize(SalesRep));

        if (IsAlias(normalized, "FinancialController", "RevenueOps", "CFO", "ChiefFinancialOfficer(CFO)".Replace(" ", "")))
            return Array.FindIndex(RoleHierarchy, r => Normalize(r) == Normalize(RevenueOps));

        for (var i = 0; i < RoleHierarchy.Length; i++)
        {
            if (string.Equals(Normalize(RoleHierarchy[i]), normalized, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private static string Normalize(string role) =>
        role.Replace(" ", string.Empty).Replace("_", string.Empty);

    private static bool IsAlias(string normalized, params string[] aliases) =>
        aliases.Any(a => string.Equals(Normalize(a), normalized, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Resolves the caller's effective approver role from JWT role claims.
/// </summary>
public static class ApproverRoleResolver
{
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
    /// Collects role claims from common JWT claim types ("role", ClaimTypes.Role, MS schema).
    /// </summary>
    public static string ResolveFromPrincipal(ClaimsPrincipal? user)
    {
        if (user is null) return string.Empty;

        var roles = user.FindAll("role")
            .Concat(user.FindAll(ClaimTypes.Role))
            .Concat(user.FindAll("http://schemas.microsoft.com/ws/2008/06/identity/claims/role"))
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        return ResolveHighestApproverRole(roles);
    }
}
