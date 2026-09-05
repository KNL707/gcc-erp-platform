namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// Extracted from AiToolRegistry (W1) so both the Web-side chat dispatcher
/// AND Api-side AiOrchestration handlers can apply the identical scoping
/// rule without AiOrchestration referencing Web (which its own dependency
/// graph has no ambient BearerToken/circuit context to satisfy).
/// Same flagged limitation as W1: role-NAME keyword matching, not a real
/// permission-string check — see AiToolRegistry.cs's own comment.
/// </summary>
public static class AiToolScopeResolver
{
    private static readonly string[] SuperAdminRoleNames =
        ["Tenant / Platform Admin", "Security Administrator", "CRM System Administrator"];
    private static readonly (string RoleNameContains, string ToolPrefix)[] RoleScopeMap =
    [("crm", "crm_"), ("sales", "sales_"), ("campaign", "campaign_")];

    public static IReadOnlySet<string> Resolve(IReadOnlyList<string> roles, IEnumerable<string> allToolNames)
    {
        var all = allToolNames as ICollection<string> ?? allToolNames.ToList();

        if (roles.Any(r => SuperAdminRoleNames.Contains(r, StringComparer.OrdinalIgnoreCase)))
            return all.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allowedPrefixes = RoleScopeMap
            .Where(m => roles.Any(r => r.Contains(m.RoleNameContains, StringComparison.OrdinalIgnoreCase)))
            .Select(m => m.ToolPrefix).ToList();

        return all.Where(name => allowedPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}