using System.Security.Claims;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── Discount authority thresholds (Discount Authority Matrix) ─────────────────
// Enforced at application layer — Quote domain has no discount concept on lines.
//
// 0–10%   : SalesRepresentative       → auto-approve band
// 11–25%  : Sales Manager / Director  → approval required
// 26–40%  : Financial Controller      → approval required
// 40%+    : EnterpriseAdministrator   → approval required

internal static class DiscountAuthority
{
    internal const string SalesRep = "SalesRepresentative";
    internal const string SalesManager = "Sales Manager / Director";
    internal const string RevenueOps = "Financial Controller";
    internal const string Executive = "EnterpriseAdministrator";

    /// <summary>Ordered from lowest to highest authority.</summary>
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
    /// Index in <see cref="RoleHierarchy"/>, or -1 when not a recognised approver role.
    /// Comparison ignores case and spaces ("Sales Representative" → SalesRepresentative).
    /// </summary>
    internal static int IndexOfRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return -1;

        // Admin aliases → top of hierarchy (tenant operators / IES Administrator UI label).
        if (IsAdminAlias(role))
            return RoleHierarchy.Length - 1;

        var wanted = Normalize(role);
        for (var i = 0; i < RoleHierarchy.Length; i++)
        {
            if (string.Equals(Normalize(RoleHierarchy[i]), wanted, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private static string Normalize(string value) =>
        value.Replace(" ", string.Empty)
             .Replace("/", string.Empty)
             .Replace("-", string.Empty);

    /// <summary>
    /// Platform / tenant admin roles are not named EnterpriseAdministrator in JWT,
    /// but must be able to approve any discount band.
    /// </summary>
    internal static bool IsAdminAlias(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        var n = Normalize(role);
        return n.Equals("EnterpriseAdministrator", StringComparison.OrdinalIgnoreCase)
            || n.Equals("TenantAdministrator", StringComparison.OrdinalIgnoreCase)
            || n.Equals("TenantAdmin", StringComparison.OrdinalIgnoreCase)
            || n.Equals("PlatformAdministrator", StringComparison.OrdinalIgnoreCase)
            || n.Equals("PlatformAdmin", StringComparison.OrdinalIgnoreCase)
            || n.Equals("IESAdministrator", StringComparison.OrdinalIgnoreCase)
            || n.Equals("Administrator", StringComparison.OrdinalIgnoreCase)
            || n.Equals("Admin", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Resolves the caller's effective approver role from ALL role claims.
/// Returns the highest recognised hierarchy role, or empty when none qualify (fail closed).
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
    /// Collect role claims from common JWT claim types (role / roles / ClaimTypes.Role)
    /// and return the highest discount-authority role.
    /// </summary>
    public static string ResolveFromPrincipal(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
            return string.Empty;

        var roles = new List<string>();

        foreach (var c in principal.FindAll(ClaimTypes.Role))
            if (!string.IsNullOrWhiteSpace(c.Value))
                roles.Add(c.Value);

        foreach (var c in principal.FindAll("role"))
            if (!string.IsNullOrWhiteSpace(c.Value))
                roles.Add(c.Value);

        foreach (var c in principal.FindAll("roles"))
        {
            if (string.IsNullOrWhiteSpace(c.Value)) continue;
            // Some issuers put comma-separated roles in a single claim.
            foreach (var part in c.Value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                roles.Add(part);
        }

        return ResolveHighestApproverRole(roles);
    }
}
