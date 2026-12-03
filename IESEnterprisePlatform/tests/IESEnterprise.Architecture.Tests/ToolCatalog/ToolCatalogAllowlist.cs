namespace IESEnterprise.Architecture.Tests.ToolCatalog;

/// <summary>
/// Reviewed, intentional differences between the four tool sources. Add an entry only with a reason a reviewer can check.
/// A stale entry (one that no longer matches a real difference) fails the sync test, so this list cannot rot.
/// </summary>
internal static class ToolCatalogAllowlist
{
    public static ToolSyncAllowlist Current { get; } = new(
        NotExposedToAgents: new Dictionary<string, string>
        {
            // Example: ["crm_some_admin_tool"] = "Human-only, deliberately not offered to the planner.",
        },
        CatalogNotExecutable: new Dictionary<string, string>
        {
            // Example: ["crm_upload_opportunity_attachment"] = "Executor handler throws NotImplementedException (file upload " +
            //     "cannot be expressed as JSON args). Remove from the planner catalog, then delete this entry.",
        },
        ExecutorOnly: new Dictionary<string, string>
        {
        },
        IdentityArgsAllowed: new Dictionary<(string Tool, string Arg), string>
        {
            // Example: [("crm_assign_opportunity", "assignedToUserId")] = "Target of the assignment, not the actor.",
        });
}