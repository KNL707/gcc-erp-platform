using IESEnterprise.McpServer;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace IESEnterprise.McpServer.Tools;

/// <summary>
/// P6 Quote Assistant extras — issue (not approve) and add bundle. Never approve.
/// </summary>
[McpServerToolType]
public static class SalesQuoteAssistTools
{
    [McpServerTool(Name = "sales_issue_quote"), Description(
        "Issues a Draft quote (status becomes Issued). Does NOT approve discounts. " +
        "Approval remains a human-only path outside the agent.")]
    public static async Task SalesIssueQuote(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid quoteId,
        CancellationToken ct = default)
    {
        await api.IssueQuoteAsync(
            context.RequireBearerToken(), tenantSlug, quoteId,
            new IssueQuoteRequest(tenantId, businessUnitId), ct);
    }

    [McpServerTool(Name = "sales_add_bundle_to_quote"), Description(
        "Adds a product bundle to a quote with Price Book pricing (P2-07). Does NOT approve the quote.")]
    public static async Task SalesAddBundleToQuote(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid quoteId,
        Guid productBundleId, Guid priceBookId, int quantity,
        string? groupName = null,
        CancellationToken ct = default)
    {
        await api.AddBundleToQuoteAsync(
            context.RequireBearerToken(), tenantSlug, quoteId,
            new AddBundleToQuoteRequest(
                tenantId, businessUnitId, productBundleId, priceBookId, quantity,
                SelectedOptionalComponentIds: null, GroupName: groupName), ct);
    }
}
