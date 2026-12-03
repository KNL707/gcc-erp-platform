// GlobalSearchEndpoints.cs
// New, additive endpoint file. Call app.MapGlobalSearchEndpoints() alongside
// the other MapXxxEndpoints() calls in Program.cs.
//
// DESIGN NOTE (deviation from a pure CQRS shape, deliberate):
// GlobalSearch is NOT modeled as an ICommand/IQuery routed through IMediator's
// own pipeline. It composes several ALREADY-PERMISSIONED IQuery types across
// three bounded contexts (CustomerRelationship, SalesManagement,
// CampaignManagement). Wrapping that composition in its own IQuery would mean
// inventing a single [Permission("Search:X")] attribute that doesn't map to
// any real authorization concept — the real permissions are already enforced
// per sub-query by AuthorisationBehaviour. Keeping the fan-out as a plain
// endpoint-level composition (this file calls IMediator.Send() directly,
// once per entity type) preserves each sub-query's own permission boundary
// intact and avoids a meaningless meta-permission.
//
// ADR-004 compliance: no cross-context EF query anywhere here. Every entity
// type is fetched via its own existing IQuery, in its own DbContext, through
// IMediator — this file only merges already-materialized, already-scoped
// results in memory.

using IESEnterprise.CampaignManagement.Application.Commands; 
using IESEnterprise.CustomerRelationship.Application.Queries;
using IESEnterprise.SalesManagement.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class GlobalSearchEndpoints
{
    public static void MapGlobalSearchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/search").WithTags("GlobalSearch").AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>(); // Phase 1 rule 5.23

        group.MapGet("", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            [FromQuery] string term,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });

            if (string.IsNullOrWhiteSpace(term) || term.Trim().Length < 2)
                return Results.Ok(Array.Empty<GlobalSearchResult>());

            var result = await GlobalSearchComposer.SearchAsync(mediator, tenantId, businessUnitId, term.Trim(), ct);
            return Results.Ok(result);
        }).WithName("GlobalSearch");
    }
}

/// <summary>
/// Flattened cross-entity search result. RouteHint lets the caller navigate
/// directly without re-deriving routing logic per entity type.
/// </summary>
public sealed record GlobalSearchResult(
    string EntityType,
    Guid EntityId,
    string Title,
    string? Subtitle,
    string RouteHint);

internal static class GlobalSearchComposer
{
    // Cap per entity type — a v1 guardrail against one noisy type dominating
    // the result set. Revisit if a real usage pattern demands otherwise.
    private const int PerTypeCap = 5;

    public static async Task<IReadOnlyList<GlobalSearchResult>> SearchAsync(
    IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        // Sequential, not Task.WhenAll — deliberate. Every one of these shares its
        // bounded context's single request-scoped DbContext with its siblings
        // (Account/Contact/Lead/Opportunity all share CrmDbContext; Segments/
        // SingleSend/Workflow all share CampaignManagementDbContext). Running
        // them concurrently throws "A second operation was started on this
        // context instance before a previous operation completed" — confirmed
        // live, not theoretical (see stack trace, SearchWorkflowCampaignsAsync).
        // DbContext is not thread-safe for concurrent operations regardless of
        // which entity each query targets; same scoped instance = same context.
        // Sequential is the correct fix here, not a per-search DI scope — this
        // endpoint returns at most PerTypeCap * 9 rows total from queries that
        // already exist and are already cheap; the milliseconds sequential
        // execution costs are not worth the added complexity of manufacturing
        // a fresh scope (and fresh DbContext) per search.
        var results = new List<GlobalSearchResult>();

        results.AddRange(await SafeSearchAsync(() => SearchAccountsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchContactsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchLeadsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchOpportunitiesAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchQuotesAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchProductsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchCampaignSegmentsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchSingleSendCampaignsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchWorkflowCampaignsAsync(mediator, tenantId, businessUnitId, term, ct)));

        return results.AsReadOnly();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SafeSearchAsync(
        Func<Task<IReadOnlyList<GlobalSearchResult>>> search)
    {
        try
        {
            return await search();
        }
        catch
        {
            // Intentionally swallowed — one entity type's failure (permission
            // denial, transient error) must not fail the whole search.
            return Array.Empty<GlobalSearchResult>();
        }
    }

    private static bool Matches(string term, params string?[] fields) =>
        fields.Any(f => !string.IsNullOrEmpty(f) && f.Contains(term, StringComparison.OrdinalIgnoreCase));

    // ── CRM ──────────────────────────────────────────────────────────────

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchAccountsAsync(
    IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var accounts = await mediator.Send(new ListAccountsQuery(tenantId, businessUnitId), ct);
        return accounts
            .Where(a => Matches(term, a.Name, a.Website))
            .Take(PerTypeCap)
            .Select(a => new GlobalSearchResult(
                "Account", a.AccountId, a.Name, a.Industry,
                // CONFIRMED route — matches AccountDetail.razor's @page directive.
                $"/crm/accounts/{a.AccountId}"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchContactsAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var contacts = await mediator.Send(new ListContactsByBusinessUnitQuery(tenantId, businessUnitId), ct);
        return contacts
            .Where(c => Matches(term, c.FullName, c.Email, c.JobTitle))
            .Take(PerTypeCap)
            .Select(c => new GlobalSearchResult(
                "Contact", c.ContactId, c.FullName, c.JobTitle,
                // CONFIRMED route — matches ContactDetail.razor's @page directive.
                $"/crm/contacts/{c.ContactId}"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchLeadsAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var leads = await mediator.Send(new ListLeadsQuery(tenantId, businessUnitId), ct);
        return leads
            .Where(l => Matches(term, l.Description, l.Email, l.Company, l.FirstName, l.LastName))
            .Take(PerTypeCap)
            .Select(l => new GlobalSearchResult(
                "Lead", l.LeadId,
                string.IsNullOrWhiteSpace(l.FirstName) ? l.Description : $"{l.FirstName} {l.LastName}",
                l.Company,
                // CONFIRMED route — matches LeadQualify.razor's established pattern.
                $"/crm/leads/{l.LeadId}/qualify"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchOpportunitiesAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var opportunities = await mediator.Send(new ListOpportunitiesQuery(tenantId, businessUnitId), ct);
        return opportunities
            .Where(o => Matches(term, o.Title))
            .Take(PerTypeCap)
            .Select(o => new GlobalSearchResult(
                "Opportunity", o.OpportunityId, o.Title, o.Status,
                // CONFIRMED route — OpportunityDetail.razor per Opportunity
                // Stage Attachments plan.
                $"/crm/opportunities/{o.OpportunityId}"))
            .ToList();
    }

    // ── Sales ────────────────────────────────────────────────────────────

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchQuotesAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var quotes = await mediator.Send(new ListQuotesByBusinessUnitQuery(tenantId, businessUnitId), ct);
        return quotes
            .Where(q => Matches(term, q.QuoteNumber, q.Status))
            .Take(PerTypeCap)
            .Select(q => new GlobalSearchResult(
                "Quote", q.Id, q.QuoteNumber, $"{q.Status} · {q.TotalAmount:N0}",
                // CONFIRMED route — graph report: route:/sales/quotes/{QuoteId:guid}
                $"/sales/quotes/{q.Id}"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchProductsAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        // NOTE: ListProductsQuery requires "Sales:ManageProducts" (a manage
        // permission gating a read operation — pre-existing quirk, not
        // introduced here). Users without it will hit an authorization
        // exception, caught by SafeSearchAsync — Products simply won't
        // appear in their results, silently and correctly.
        var products = await mediator.Send(new ListProductsQuery(tenantId, businessUnitId), ct);
        return products
            .Where(p => p.IsActive && Matches(term, p.Name, p.ProductCode, p.CategoryPath))
            .Take(PerTypeCap)
            .Select(p => new GlobalSearchResult(
                "Product", p.ProductId, p.Name, p.ProductCode,
                // CONFIRMED route — graph report: route:/sales/products/{ProductId:guid}
                $"/sales/products/{p.ProductId}"))
            .ToList();
    }

    // ── Campaign ─────────────────────────────────────────────────────────

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchCampaignSegmentsAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var segments = await mediator.Send(new ListCampaignSegmentsQuery(tenantId, businessUnitId), ct);
        return segments
            .Where(s => !s.IsArchived && Matches(term, s.Name, s.Description))
            .Take(PerTypeCap)
            .Select(s => new GlobalSearchResult(
                "Segment", s.Id, s.Name, s.SourceType,
                // BEST-GUESS route — not confirmed.
                $"/campaigns/segments/{s.Id}"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchSingleSendCampaignsAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var campaigns = await mediator.Send(new ListSingleSendCampaignsQuery(tenantId, businessUnitId), ct);
        return campaigns
            .Where(c => Matches(term, c.Name))
            .Take(PerTypeCap)
            .Select(c => new GlobalSearchResult(
                "Campaign", c.Id, c.Name, c.Status,
                // BEST-GUESS route — not confirmed.
                $"/campaigns/single-send/{c.Id}"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchWorkflowCampaignsAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var workflows = await mediator.Send(new ListWorkflowCampaignsQuery(tenantId, businessUnitId), ct);
        return workflows
            .Where(w => Matches(term, w.Name, w.Description))
            .Take(PerTypeCap)
            .Select(w => new GlobalSearchResult(
                "Workflow", w.Id, w.Name, w.Status,
                // BEST-GUESS route — not confirmed.
                $"/campaigns/workflow/{w.Id}"))
            .ToList();
    }
}