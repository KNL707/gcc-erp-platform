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
        },
        CatalogNotExecutable: new Dictionary<string, string>
        {
            // Executor has a branch but throws NotImplementedException until P5-04 reference upload.
            // Still listed in the catalog so the planner can name the capability; runtime fails closed.
            ["crm_upload_opportunity_attachment"] =
                "Executor throws NotImplementedException (file upload cannot be expressed safely as model JSON). " +
                "P5-04 will replace base64 with attachmentUploadId; keep in catalog until then.",
        },
        ExecutorOnly: new Dictionary<string, string>
        {
        },
        IdentityArgsAllowed: new Dictionary<(string Tool, string Arg), string>
        {
            [("crm_advance_opportunity_stage", "changedByUserId")] =
                "Server-injected from the requester token / circuit user; never supplied by the model.",
            [("crm_advance_opportunity_stage", "changedByUserName")] =
                "Server-injected display name; never supplied by the model.",
            [("sales_create_quote", "salesRepUserId")] =
                "Assignment target (sales rep on the quote), not the acting principal.",
        });
}
