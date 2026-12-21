using System.ComponentModel;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;

namespace IESEnterprise.McpServer.Tools;

/// <summary>
/// SLS-27 — deterministic read-only scoring / next-best-action MCP tools.
/// No UnitCost / MarginPercent (rule 5.53). No write side-effects.
/// </summary>
[McpServerToolType]
public static class SalesScoringTools
{
    [McpServerTool(Name = "sales_score_opportunity"), Description(
        "Returns a DETERMINISTIC opportunity health score (0–100), band (Healthy/AtRisk/Critical), " +
        "and factor breakdown. Does not use an LLM. Optional daysSinceLastActivity and overdueOpenTasks " +
        "improve accuracy when known from the activity timeline.")]
    public static Task<OpportunityHealthMcpDto?> SalesScoreOpportunity(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid opportunityId,
        int? daysSinceLastActivity = null,
        int overdueOpenTasks = 0,
        CancellationToken ct = default) =>
        api.GetOpportunityHealthAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, opportunityId,
            daysSinceLastActivity, overdueOpenTasks, ct);

    [McpServerTool(Name = "sales_get_next_best_action"), Description(
        "Returns the deterministic next-best-action for an opportunity derived from health factors. " +
        "Read-only; does not create tasks or change CRM state. Pair with activity tools if action requires a write.")]
    public static Task<NextBestActionMcpDto?> SalesGetNextBestAction(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid opportunityId,
        int? daysSinceLastActivity = null,
        int overdueOpenTasks = 0,
        CancellationToken ct = default) =>
        api.GetOpportunityNextBestActionAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, opportunityId,
            daysSinceLastActivity, overdueOpenTasks, ct);
}
