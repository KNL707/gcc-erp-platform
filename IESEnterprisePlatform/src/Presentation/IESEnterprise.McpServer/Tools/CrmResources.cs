using IESEnterprise.McpServer;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace IESEnterprise.McpServer.Tools;

[McpServerResourceType]
public static class CrmResources
{
    // NOTE: tenantSlug/tenantId are extra method parameters beyond what's in
    // the UriTemplate ({leadId} only) — this compiled and matched the tool
    // pattern used elsewhere in this file, but resource reads (as opposed to
    // tool calls) have NOT been runtime-tested yet this session, only tools
    // have. If a resource read fails to bind these extra parameters the way
    // tools do, that's a distinct thing to verify next, not assumed working
    // by analogy.
    [McpServerResource(UriTemplate = "crm://leads/{leadId}"), Description("A single lead, flattened with Account/Contact info.")]
    public static async Task<LeadDetailDto?> LeadResource(
        McpToolContext context, McpApiClient api, string tenantSlug, Guid tenantId, Guid leadId,
        CancellationToken ct = default) =>
        await api.GetLeadDetailAsync(context.RequireBearerToken(), tenantSlug, tenantId, leadId, ct);

    // Mirrors the Dashboard's #47 fix: derives pipeline snapshot from live Opportunity
    // data (authoritative), NOT from GET /api/sales/pipeline (SalesPipelineEntry — an
    // eventually-consistent projection that can show stale zeros for any Opportunity
    // not created via lead conversion). Do not "simplify" this to call GetPipelineAsync.
    [McpServerResource(UriTemplate = "crm://pipeline/{businessUnitId}"), Description("Pipeline snapshot derived directly from Opportunity data (same source as the Dashboard, not the stale SalesPipelineEntry projection).")]
    public static async Task<PipelineSnapshot> PipelineResource(
        McpToolContext context, McpApiClient api, string tenantSlug, Guid tenantId, Guid businessUnitId,
        CancellationToken ct = default)
    {
        var opportunities = await api.ListOpportunitiesAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct) ?? [];

        var byStage = opportunities
            .GroupBy(o => o.Status)
            .Select(g => new PipelineStageSummary(
                g.Key,
                g.Count(),
                g.Sum(o => o.EstimatedValue ?? 0m)))
            .ToList();

        return new PipelineSnapshot(byStage, opportunities);
    }

    // Calls GET /api/crm/accounts/{id} (GetAccountQuery) directly — the same
    // query the real AccountResponse-returning endpoint already uses. No
    // client-side join to Contacts here; if a future session wants contacts
    // nested into this resource, that's an explicit decision to add a new
    // server-side query for it, not something to derive client-side (rule
    // 5.33 risk — see McpApiClient.cs's comment on this same point).
    [McpServerResource(UriTemplate = "crm://accounts/{accountId}"), Description("A single account's core details.")]
    public static async Task<AccountResponse?> AccountResource(
        McpToolContext context, McpApiClient api, string tenantSlug, Guid tenantId, Guid accountId,
        CancellationToken ct = default) =>
        await api.GetAccountDetailAsync(context.RequireBearerToken(), tenantSlug, tenantId, accountId, ct);
}

public sealed record PipelineStageSummary(string Stage, int Count, decimal TotalEstimatedValue);
public sealed record PipelineSnapshot(IReadOnlyList<PipelineStageSummary> ByStage, IReadOnlyList<OpportunitySummaryDto> Opportunities);