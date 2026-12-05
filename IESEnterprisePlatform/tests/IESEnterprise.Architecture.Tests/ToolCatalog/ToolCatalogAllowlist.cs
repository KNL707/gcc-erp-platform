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
            ["crm_download_opportunity_attachment"] = "Binary file download, cannot be expressed as JSON args.",
        },
        CatalogNotExecutable: new Dictionary<string, string>
        {
        },
        ExecutorOnly: new Dictionary<string, string>
        {
        },
        IdentityArgsAllowed: new Dictionary<(string Tool, string Arg), string>
        {
            [("activity_create_task", "assignedToUserId")]   = "Assignee of the task, not the actor.",
            [("activity_schedule_call", "assignedToUserId")] = "Assignee of the call, not the actor.",
            [("sales_create_quote", "salesRepUserId")]       = "Sales rep named on the quote, not the actor.",
        });
}