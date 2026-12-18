namespace IESEnterprise.SalesManagement.Domain.Services;

/// <summary>
/// Maps commercial risk (discount % and margin %) to the minimum approver role
/// and hard-block outcomes (SLS-04 / Rule 5.52).
/// Does <b>not</b> introduce a PendingApproval quote status (ADR-024 Phase-1).
/// </summary>
public sealed class ApproverRoleResolver
{
    /// <summary>Discount at or below this % needs only sales-rep self-approval.</summary>
    public const decimal RepDiscountCeiling = 5m;

    /// <summary>Discount above rep ceiling and at or below this % needs Sales Manager.</summary>
    public const decimal ManagerDiscountCeiling = 15m;

    /// <summary>Discount above manager ceiling needs Director (or equivalent).</summary>
    public const decimal DirectorDiscountCeiling = 30m;

    public const string RoleSalesRep = "SalesRep";
    public const string RoleSalesManager = "SalesManager";
    public const string RoleSalesDirector = "SalesDirector";
    public const string RoleCfo = "Cfo";

    /// <summary>
    /// Returns the minimum role name required to accept an Issued quote
    /// given the effective total discount percent (0–100).
    /// </summary>
    public string ResolveRequiredRoleForDiscount(decimal totalDiscountPercent)
    {
        if (totalDiscountPercent < 0m)
            totalDiscountPercent = 0m;

        if (totalDiscountPercent <= RepDiscountCeiling)
            return RoleSalesRep;

        if (totalDiscountPercent <= ManagerDiscountCeiling)
            return RoleSalesManager;

        if (totalDiscountPercent <= DirectorDiscountCeiling)
            return RoleSalesDirector;

        return RoleCfo;
    }

    /// <summary>
    /// True when the caller's role meets or exceeds the role required for the discount.
    /// Role comparison is by known ladder order, not string equality alone.
    /// </summary>
    public bool RoleSatisfies(string? callerRole, string requiredRole)
    {
        if (string.IsNullOrWhiteSpace(callerRole))
            return false;

        var callerRank = Rank(callerRole);
        var requiredRank = Rank(requiredRole);
        return callerRank >= requiredRank;
    }

    private static int Rank(string role)
    {
        return role.Trim() switch
        {
            RoleSalesRep => 1,
            RoleSalesManager => 2,
            RoleSalesDirector => 3,
            RoleCfo => 4,
            // Broad aliases seen in JWT claims
            "Admin" or "TenantAdmin" or "System" => 4,
            _ => 0,
        };
    }
}
