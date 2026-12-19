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
    private const int PerTypeCap = 5;

    public static async Task<IReadOnlyList<GlobalSearchResult>> SearchAsync(
    IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var results = new List<GlobalSearchResult>();

        results.AddRange(await SafeSearchAsync(() => SearchAccountsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchContactsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchLeadsAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchOpportunitiesAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchQuotesAsync(mediator, tenantId, businessUnitId, term, ct)));
        results.AddRange(await SafeSearchAsync(() => SearchSalesOrdersAsync(mediator, tenantId, businessUnitId, term, ct)));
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
            return Array.Empty<GlobalSearchResult>();
        }
    }

    private static bool Matches(string term, params string?[] fields) =>
        fields.Any(f => !string.IsNullOrEmpty(f) && f.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchAccountsAsync(
    IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var accounts = await mediator.Send(new ListAccountsQuery(tenantId, businessUnitId), ct);
        return accounts
            .Where(a => Matches(term, a.Name, a.Website))
            .Take(PerTypeCap)
            .Select(a => new GlobalSearchResult(
                "Account", a.AccountId, a.Name, a.Industry,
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
                $"/crm/opportunities/{o.OpportunityId}"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchQuotesAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var quotes = await mediator.Send(new ListQuotesByBusinessUnitQuery(tenantId, businessUnitId), ct);
        return quotes
            .Where(q => Matches(term, q.QuoteNumber, q.Status))
            .Take(PerTypeCap)
            .Select(q => new GlobalSearchResult(
                "Quote", q.Id, q.QuoteNumber, $"{q.Status} · {q.TotalAmount:N0}",
                $"/sales/quotes/{q.Id}"))
            .ToList();
    }

    /// <summary>SLS-11 — SalesOrder in global search.</summary>
    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchSalesOrdersAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var orders = await mediator.Send(new ListSalesOrdersByBusinessUnitQuery(tenantId, businessUnitId), ct);
        return orders
            .Where(o => Matches(term, o.OrderNumber, o.Status, o.BaseCurrencyCode))
            .Take(PerTypeCap)
            .Select(o => new GlobalSearchResult(
                "SalesOrder", o.Id, o.OrderNumber, $"{o.Status} · {o.GrandTotal:N0}",
                $"/sales/orders/{o.Id}"))
            .ToList();
    }

    /// <summary>SLS-15B-3 — Sales Customer master in global search.</summary>
    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchCustomersAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var customers = await mediator.Send(new ListCustomersByBusinessUnitQuery(tenantId, businessUnitId), ct);
        return customers
            .Where(c => Matches(term, c.CustomerNumber, c.LegalName, c.TradingName, c.Status))
            .Take(PerTypeCap)
            .Select(c => new GlobalSearchResult(
                "Customer", c.CustomerId, c.LegalName, $"{c.CustomerNumber} · {c.Status}",
                $"/sales/customers/{c.CustomerId}"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchProductsAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var products = await mediator.Send(new ListProductsQuery(tenantId, businessUnitId), ct);
        return products
            .Where(p => p.IsActive && Matches(term, p.Name, p.ProductCode, p.CategoryPath))
            .Take(PerTypeCap)
            .Select(p => new GlobalSearchResult(
                "Product", p.ProductId, p.Name, p.ProductCode,
                $"/sales/products/{p.ProductId}"))
            .ToList();
    }

    private static async Task<IReadOnlyList<GlobalSearchResult>> SearchCampaignSegmentsAsync(
        IMediator mediator, Guid tenantId, Guid businessUnitId, string term, CancellationToken ct)
    {
        var segments = await mediator.Send(new ListCampaignSegmentsQuery(tenantId, businessUnitId), ct);
        return segments
            .Where(s => !s.IsArchived && Matches(term, s.Name, s.Description))
            .Take(PerTypeCap)
            .Select(s => new GlobalSearchResult(
                "Segment", s.Id, s.Name, s.SourceType,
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
                $"/campaigns/workflow/{w.Id}"))
            .ToList();
    }
}
