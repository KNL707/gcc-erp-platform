namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P2-04 (partial): single inventory of tool names the workflow executor supports.
/// <see cref="McpToolCatalog"/> definitions and the consumer if-chain must stay in sync
/// with this set. A full attribute-driven catalog generation is still TODO; this set is
/// the contract the sync test asserts against.
/// </summary>
public static class McpToolCatalogSync
{
    /// <summary>
    /// Names handled by AiWorkflowRunApprovedConsumer.InvokeToolAsync (and expected in McpToolCatalog).
    /// </summary>
    public static readonly IReadOnlySet<string> ExecutorToolNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "crm_list_leads",
        "crm_get_lead_detail",
        "crm_list_accounts",
        "crm_list_contacts",
        "crm_list_opportunity_attachments",
        "crm_get_pipeline_snapshot",
        "crm_create_lead",
        "crm_convert_lead",
        "crm_set_lead_qualification",
        "crm_advance_opportunity_stage",
        "crm_upload_opportunity_attachment",
        "sales_list_products",
        "sales_get_product_detail",
        "sales_list_price_books",
        "sales_get_price_book_entries",
        "sales_get_quote_detail",
        "sales_create_quote",
        "sales_add_quote_line",
        "sales_set_quote_price_book",
        "campaign_list_email_templates",
        "campaign_get_email_template",
        "campaign_list_segments",
        "campaign_list_single_send_campaigns",
        "campaign_get_single_send_campaign",
        "campaign_get_send_status",
        "campaign_list_workflow_campaigns",
        "campaign_get_workflow_campaign",
        "campaign_create_email_template",
        "campaign_archive_email_template",
        "campaign_unarchive_email_template",
        // P2-09 activity timestamps
        "activity_create_task",
        "activity_log_call",
        "activity_schedule_call",
        "activity_log_meeting",
        "activity_create_note",
    };

    /// <summary>
    /// Returns catalog names not present in the executor inventory (definition-only drift).
    /// </summary>
    public static IReadOnlyList<string> CatalogNamesMissingFromExecutor()
    {
        var catalogNames = McpToolCatalog.All.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return catalogNames.Except(ExecutorToolNames, StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
    }

    /// <summary>
    /// Returns executor names not present in the catalog (executor-only drift).
    /// </summary>
    public static IReadOnlyList<string> ExecutorNamesMissingFromCatalog()
    {
        var catalogNames = McpToolCatalog.All.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return ExecutorToolNames.Except(catalogNames, StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
    }
}
