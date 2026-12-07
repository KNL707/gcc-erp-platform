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
            // Binary download — not safe/useful as an agent-planned JSON tool.
            ["crm_download_opportunity_attachment"] =
                "Returns file bytes; agents use list metadata only. Keep as MCP helper, not planner catalog.",
        },
        CatalogNotExecutable: new Dictionary<string, string>(),
        ExecutorOnly: new Dictionary<string, string>
        {
            // Implemented as McpServerResource (CrmResources.PipelineResource), not McpServerTool.
            // Catalog/registry/executor expose the same name for agent use.
            ["crm_get_pipeline_snapshot"] =
                "Backed by [McpServerResource] PipelineResource, not [McpServerTool]. Name is intentional for agent tools.",
        },
        IdentityArgsAllowed: new Dictionary<(string Tool, string Arg), string>
        {
            [("sales_create_quote", "salesRepUserId")] =
                "Assignment target (sales rep on the quote), not the acting principal.",
            [("activity_create_task", "assignedToUserId")] =
                "Assignment target (who owns the task), not the acting principal.",
            [("activity_schedule_call", "assignedToUserId")] =
                "Assignment target (who should make the call), not the acting principal.",
        });
}
