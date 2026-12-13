using IESEnterprise.AuditLog.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

// ── DTOs (match ApiClient.cs shapes exactly) ─────────────────────────────────

public sealed record PipelineEntryDto(
    Guid Id,
    Guid OpportunityId,
    string Stage,
    decimal? EstimatedValue,
    decimal? WeightedValue,
    bool IsOpen,
    bool IsWon,
    bool IsLost);

public sealed record ForecastDto(
    string Stage,
    int OpportunityCount,
    decimal TotalWeightedValue);

public sealed record QuoteSummaryDto(
    Guid Id,
    string QuoteNumber,
    string Status,
    decimal TotalAmount,
    DateTimeOffset CreatedAt,
    Guid? OpportunityId = null);

public sealed record QuoteLineDto(
    Guid Id,
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId,
    string? AppliedPricingMethod,
    decimal? ListUnitPrice,
    Guid? ParentQuoteLineId = null,
    Guid? QuoteLineGroupId = null,
    string? ChangeOrigin = null,
    Guid? AiCorrelationId = null);

public sealed record QuoteDetailDto(
    Guid Id,
    string QuoteNumber,
    string Status,
    decimal TotalAmount,
    decimal CustomerTotal,
    decimal TotalDiscountPercent,
    Guid? AccountId,
    Guid? ContactId,
    Guid? SalesRepUserId,
    decimal? AdditionalDiscountPercent,
    decimal? MarkupPercent,
    IReadOnlyList<QuoteLineDto> Lines,
    Guid? OpportunityId = null,
    string? Notes = null,
    DateOnly? ValidUntil = null,
    Guid? PriceBookId = null,
    string? ChangeOrigin = null,
    Guid? AiCorrelationId = null);

public sealed record SalesMethodSummaryDto(
    Guid MethodId,
    string Name,
    bool IsActive,
    int StageCount);

public sealed record SalesTerritoryDto(
    Guid TerritoryId,
    string Name,
    string Type,
    bool IsActive,
    int RepCount);


public sealed record PriceBookSummaryDto(
    Guid PriceBookId,
    string Name,
    Guid? BusinessUnitId,
    bool IsActive,
    int EntryCount);

// FIXED — client's ApiClient.cs ProductSummaryDto declares ProductId as
// [property: JsonPropertyName("Id")], expecting the JSON key "Id". This
// server-side record had no matching attribute, so under the default
// camelCase naming policy it serialized as "productId" instead. The client
// found no "Id" key in the payload and silently defaulted ProductId to
// Guid.Empty — every row, not just bundle rows (confirmed via breakpoint:
// the deserialized ProductSummaryDto had Guid.Empty for ProductId while
// every other field, e.g. IsBundleParent, was correct — a name-mismatch
// on exactly one property, not a positional-argument shift). This is the
// root cause of the "eye" button and row-expand chevron both navigating to
// /sales/products/00000000-0000-0000-0000-000000000000 instead of the real
// product id. Do not remove this attribute without also updating
// ApiClient.cs's ProductSummaryDto to match — both sides must agree.
public sealed record ProductSummaryDto(
    [property: System.Text.Json.Serialization.JsonPropertyName("Id")] Guid ProductId,
    string Name, string? ProductCode, bool IsActive,
    string PricingMethod, Guid? ProductFamilyId, bool IsBundleParent = false,    
    string LifecycleStatus = "Active",
    string? CategoryPath = null);

public sealed record ProductFamilyDto(
    Guid ProductFamilyId,
    string Name,
    string? Description,
    bool IsActive,
    int SortOrder);

public sealed record PriceRuleConditionDto(
    Guid ConditionId, string FieldName, string Operator, string Value);

public sealed record PriceRuleSummaryDto(
    Guid PriceRuleId,
    string Name,
    Guid? BusinessUnitId,
    bool IsActive,
    int Priority,
    decimal DiscountPercent,
    IReadOnlyList<PriceRuleConditionDto> Conditions);

public sealed record DiscountScheduleTierDto(
    Guid TierId, decimal MinQuantity, decimal? MaxQuantity, decimal DiscountPercent);

public sealed record DiscountScheduleSummaryDto(
    Guid DiscountScheduleId,
    string Name,
    Guid? BusinessUnitId,
    bool IsActive,
    DateTimeOffset? EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    IReadOnlyList<DiscountScheduleTierDto> Tiers);

public sealed record PendingApprovalQuoteDto(
    Guid QuoteId,
    string QuoteNumber,
    Guid? OpportunityId,
    decimal TotalAmount,
    decimal DiscountPercent,
    string RequiredApproverRole,
    bool RequiresApprovalBeyondAutoApprove,
    DateOnly ValidUntil);


// ── Pipeline queries ──────────────────────────────────────────────────────────

[Permission("SalesTerritory:Read")]
public sealed record GetPipelineQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<PipelineEntryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

[Permission("SalesTerritory:Read")]
public sealed record GetForecastQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<ForecastDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Quote queries ─────────────────────────────────────────────────────────────

[Permission("Quote:Read")]
public sealed record ListQuotesByOpportunityQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId) : IQuery<IReadOnlyList<QuoteSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

[Permission("Quote:Read")]
public sealed record ListQuotesByBusinessUnitQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid? OpportunityId = null) : IQuery<IReadOnlyList<QuoteSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}


[Permission("Quote:Approve")]
public sealed record GetQuotesPendingApprovalQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    string? RequiredApproverRole = null) // optional filter — e.g. "show me
                                         // only what I (Sales Manager) can act on"
    : IQuery<IReadOnlyList<PendingApprovalQuoteDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

[Permission("Quote:Read")]
public sealed record GetQuoteDetailQuery(
    Guid TenantId,
    Guid QuoteId) : IQuery<QuoteDetailDto?>;


internal sealed class GetQuoteDetailQueryHandler(IQuoteRepository quoteRepository)
    : IRequestHandler<GetQuoteDetailQuery, QuoteDetailDto?>
{
    public async Task<QuoteDetailDto?> Handle(GetQuoteDetailQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var quoteId = new QuoteId(query.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct);
        if (quote is null) return null;

        return new QuoteDetailDto(
                    quote.Id.Value, quote.QuoteNumber, quote.Status.ToString(),
                    quote.TotalAmount, quote.CustomerTotal, quote.TotalDiscountPercent,
                    quote.AccountId, quote.ContactId, quote.SalesRepUserId,
                    quote.AdditionalDiscountPercent, quote.MarkupPercent,
                    quote.Lines
                        .Select(l => new QuoteLineDto(
                            l.Id, l.Description, l.Quantity, l.UnitPrice,
                            l.ProductId, l.AppliedPricingMethod, l.ListUnitPrice,
                            l.ParentQuoteLineId, l.QuoteLineGroupId,
                            ChangeOrigin: l.ChangeOrigin, AiCorrelationId: l.AiCorrelationId))
                        .ToList()
                        .AsReadOnly(),
                    quote.OpportunityId,
                    quote.Notes,
                    quote.ValidUntil,
                    quote.PriceBookId,
                    ChangeOrigin: quote.ChangeOrigin,
                    AiCorrelationId: quote.AiCorrelationId);
    }
}

// ── Sales Method queries ──────────────────────────────────────────────────────

[Permission("SalesMethod:Manage")]
public sealed record ListSalesMethodsQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<SalesMethodSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Territory queries ─────────────────────────────────────────────────────────

[Permission("SalesTerritory:Read")]
public sealed record ListTerritoriesQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<SalesTerritoryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Price List queries ────────────────────────────────────────────────────────

[Permission("Sales:ManagePriceBooks")]
public sealed record ListPriceBooksQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<PriceBookSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

[Permission("Sales:ManageProducts")]
public sealed record ListProductsQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<ProductSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

[Permission("Sales:ManageProducts")]
public sealed record ListProductsForPriceBookQuery(
    Guid TenantId,
    Guid PriceBookId) : IQuery<IReadOnlyList<ProductSummaryDto>>;


// Tenant-wide product list — no BU filter. Used by PriceBooks.razor's "Add
// Entry" picker, since a tenant-wide PriceBook can carry entries for
// products from any BU under the tenant (Product itself is required-BU
// per Product.cs, but PriceBook is not — Session 0's scoping table).
// Not IBusinessUnitScoped — deliberately tenant-only, same rationale as
// ListProductFamiliesQuery below.
[Permission("Sales:ManageProducts")]
public sealed record ListProductsByTenantQuery(Guid TenantId) : IQuery<IReadOnlyList<ProductSummaryDto>>;

// ProductFamily is deliberately tenant-global, not BU-scoped — see
// ProductFamily.cs's own header comment. No IBusinessUnitScoped here.
[Permission("Sales:ManageProducts")]
public sealed record ListProductFamiliesQuery(Guid TenantId) : IQuery<IReadOnlyList<ProductFamilyDto>>;

// ── Query Handlers ────────────────────────────────────────────────────────────

// GetPipelineQueryHandler — injects SalesDbContext directly to use Database.SqlQuery
// which completely bypasses global filters and ValueConverter.Sanitize (v9 rule 5.11).
internal sealed class GetPipelineQueryHandler(SalesDbContext db)
    : IRequestHandler<GetPipelineQuery, IReadOnlyList<PipelineEntryDto>>
{
    public async Task<IReadOnlyList<PipelineEntryDto>> Handle(
        GetPipelineQuery query, CancellationToken ct)
    {
        var tenantId = query.TenantId;
        var businessUnitId = query.BusinessUnitId;

        var rows = await db.Database
            .SqlQuery<PipelineRawRow>($"""
                SELECT
                    Id,
                    OpportunityId,
                    CurrentStage                                                          AS Stage,
                    EstimatedValue,
                    CAST(EstimatedValue * ProbabilityPercent / 100.0 AS decimal(18,4))   AS WeightedValue,
                    CAST(CASE WHEN IsWon = 0 AND IsLost = 0 THEN 1 ELSE 0 END AS bit)   AS IsOpen,
                    IsWon,
                    IsLost,
                    ReadinessScore,
                    PurchaseLikelihood
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId       = {tenantId}
                  AND BusinessUnitId = {businessUnitId}
                  AND IsWon  = 0
                  AND IsLost = 0
                ORDER BY CurrentStage, EstimatedValue DESC
                """)
            .ToListAsync(ct);

        return rows
            .Select(r => new PipelineEntryDto(
                r.Id, r.OpportunityId, r.Stage,
                r.EstimatedValue, r.WeightedValue,
                r.IsOpen, r.IsWon, r.IsLost))
            .ToList()
            .AsReadOnly();
    }

    private sealed class PipelineRawRow
    {
        public Guid Id { get; set; }
        public Guid OpportunityId { get; set; }
        public string Stage { get; set; } = null!;
        public decimal? EstimatedValue { get; set; }
        public decimal? WeightedValue { get; set; }
        public bool IsOpen { get; set; }
        public bool IsWon { get; set; }
        public bool IsLost { get; set; }
    }
}

internal sealed class GetForecastQueryHandler(SalesDbContext db)
    : IRequestHandler<GetForecastQuery, IReadOnlyList<ForecastDto>>
{
    public async Task<IReadOnlyList<ForecastDto>> Handle(
        GetForecastQuery query, CancellationToken ct)
    {
        var tenantId = query.TenantId;
        var businessUnitId = query.BusinessUnitId;

        var rows = await db.Database
            .SqlQuery<ForecastRawRow>($"""
                SELECT
                    CurrentStage                                          AS Stage,
                    COUNT(*)                                              AS OpportunityCount,
                    CAST(SUM(EstimatedValue * ProbabilityPercent / 100.0)
                         AS decimal(18,4))                                AS TotalWeightedValue
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId       = {tenantId}
                  AND BusinessUnitId = {businessUnitId}
                  AND IsWon  = 0
                  AND IsLost = 0
                GROUP BY CurrentStage
                ORDER BY CurrentStage
                """)
            .ToListAsync(ct);

        return rows
            .Select(r => new ForecastDto(r.Stage, r.OpportunityCount, r.TotalWeightedValue))
            .ToList()
            .AsReadOnly();
    }

    private sealed class ForecastRawRow
    {
        public string Stage { get; set; } = null!;
        public int OpportunityCount { get; set; }
        public decimal TotalWeightedValue { get; set; }
    }
}

internal sealed class ListQuotesByOpportunityHandler(IQuoteRepository quoteRepository)
    : IRequestHandler<ListQuotesByOpportunityQuery, IReadOnlyList<QuoteSummaryDto>>
{
    public async Task<IReadOnlyList<QuoteSummaryDto>> Handle(
        ListQuotesByOpportunityQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var quotes = await quoteRepository.FindByOpportunityAsync(
            query.OpportunityId, tenantId, ct);

        return quotes
            .Select(q => new QuoteSummaryDto(
                q.Id.Value, q.QuoteNumber, q.Status.ToString(),
                q.TotalAmount, DateTimeOffset.UtcNow, q.OpportunityId))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListQuotesByBusinessUnitHandler(IQuoteRepository quoteRepository)
    : IRequestHandler<ListQuotesByBusinessUnitQuery, IReadOnlyList<QuoteSummaryDto>>
{
    public async Task<IReadOnlyList<QuoteSummaryDto>> Handle(
        ListQuotesByBusinessUnitQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var quotes = query.OpportunityId.HasValue
            ? await quoteRepository.FindByOpportunityAsync(query.OpportunityId.Value, tenantId, ct)
            : await quoteRepository.FindByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        return quotes
            .Select(q => new QuoteSummaryDto(
                q.Id.Value, q.QuoteNumber, q.Status.ToString(),
                q.TotalAmount, DateTimeOffset.UtcNow, q.OpportunityId))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListSalesMethodsQueryHandler(ISalesMethodRepository salesMethodRepository)
    : IRequestHandler<ListSalesMethodsQuery, IReadOnlyList<SalesMethodSummaryDto>>
{
    public async Task<IReadOnlyList<SalesMethodSummaryDto>> Handle(
        ListSalesMethodsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var methods = await salesMethodRepository.FindByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return methods
            .Select(m => new SalesMethodSummaryDto(
                m.Id.Value, m.Name, m.IsActive, m.Stages.Count()))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListTerritoriesQueryHandler(ISalesTerritoryRepository salesTerritoryRepository)
    : IRequestHandler<ListTerritoriesQuery, IReadOnlyList<SalesTerritoryDto>>
{
    public async Task<IReadOnlyList<SalesTerritoryDto>> Handle(
        ListTerritoriesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var territories = await salesTerritoryRepository.FindByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return territories
            .Select(t => new SalesTerritoryDto(
                t.Id.Value, t.Name, t.Type.ToString(),
                t.IsActive, t.Representatives.Count()))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListPriceBooksQueryHandler(IPriceBookRepository priceBookRepository)
    : IRequestHandler<ListPriceBooksQuery, IReadOnlyList<PriceBookSummaryDto>>
{
    public async Task<IReadOnlyList<PriceBookSummaryDto>> Handle(
        ListPriceBooksQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        // FindActiveByBusinessUnitAsync (per PriceBookRepository.cs delivered
        // earlier) already returns tenant-wide books (BusinessUnitId == null)
        // PLUS books restricted to this specific BU — no extra filtering
        // needed here.
        var books = await priceBookRepository.FindActiveByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return books
            .Select(p => new PriceBookSummaryDto(
                p.Id.Value, p.Name, p.BusinessUnitId, p.IsActive, p.Entries.Count()))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListProductsQueryHandler(
    IProductRepository productRepository,
    IProductCategoryRepository productCategoryRepository)   // NEW
    : IRequestHandler<ListProductsQuery, IReadOnlyList<ProductSummaryDto>>
{
    public async Task<IReadOnlyList<ProductSummaryDto>> Handle(
        ListProductsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var products = await productRepository.FindByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        // NEW — one batched category fetch instead of a per-product lookup.
        var categories = await productCategoryRepository.FindByTenantAsync(tenantId, ct);
        var categoryPaths = categories.ToDictionary(c => c.Id.Value, c => c.Path);

        return products
            .Select(p => new ProductSummaryDto(
                p.Id.Value, p.Name, p.ProductCode, p.IsActive,
                p.PricingMethod.ToString(), p.ProductFamilyId?.Value,
                p.IsBundle,
                p.LifecycleStatus.ToString(),
                p.ProductCategoryId is not null && categoryPaths.TryGetValue(p.ProductCategoryId.Value, out var path)
                ? path
                : null))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListProductsByTenantQueryHandler(IProductRepository productRepository, SalesDbContext db)
    : IRequestHandler<ListProductsByTenantQuery, IReadOnlyList<ProductSummaryDto>>
{
    public async Task<IReadOnlyList<ProductSummaryDto>> Handle(
        ListProductsByTenantQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var products = await productRepository.FindByTenantAsync(tenantId, ct);

        // Bundle-parent detection via raw SQL — LINQ over VO-converted
        // columns on this DbContext has repeatedly hit "Object must
        // implement IConvertible"; raw SQL sidesteps that for this lookup.
        var schema = db.Model.GetDefaultSchema() ?? "sales";
        var bundleParentSql = $"SELECT DISTINCT [ParentProductId] FROM [{schema}].[ProductBundles]";
        var bundleParentIds = (await db.Database
            .SqlQueryRaw<Guid>(bundleParentSql)
            .ToListAsync(ct))
            .ToHashSet();

        return products
                .Select(p => new ProductSummaryDto(
                    ProductId: p.Id.Value,
                    Name: p.Name,
                    ProductCode: p.ProductCode,
                    IsActive: p.IsActive,
                    PricingMethod: p.PricingMethod.ToString(),
                    ProductFamilyId: p.ProductFamilyId?.Value,
                    IsBundleParent: p.IsBundle))
                .ToList()
                .AsReadOnly();
    }
}
internal sealed class ListProductsForPriceBookQueryHandler(
    IPriceBookRepository priceBookRepository,
    IProductRepository productRepository,
    SalesDbContext db)
    : IRequestHandler<ListProductsForPriceBookQuery, IReadOnlyList<ProductSummaryDto>>
{
    public async Task<IReadOnlyList<ProductSummaryDto>> Handle(
        ListProductsForPriceBookQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var priceBookId = new PriceBookId(query.PriceBookId);

        var priceBook = await priceBookRepository.FindByIdAsync(priceBookId, tenantId, ct)
            ?? throw new SalesDomainException($"PriceBook '{query.PriceBookId}' was not found.");

        // Bundle-parent detection via raw SQL — same fix as
        // ListProductsByTenantQueryHandler/ListProductsQueryHandler above.
        // Computed once outside the loop below, not per-entry.
        var schema = db.Model.GetDefaultSchema() ?? "sales";
        var bundleParentSql = $"SELECT DISTINCT [ParentProductId] FROM [{schema}].[ProductBundles]";
        var bundleParentIds = (await db.Database
            .SqlQueryRaw<Guid>(bundleParentSql)
            .ToListAsync(ct))
            .ToHashSet();

        var results = new List<ProductSummaryDto>();
        foreach (var entry in priceBook.Entries)
        {
            var product = await productRepository.FindByIdAsync(entry.ProductId, tenantId, ct);
            if (product is not null)
            {
                results.Add(new ProductSummaryDto(
                    ProductId: product.Id.Value,
                    Name: product.Name,
                    ProductCode: product.ProductCode,
                    IsActive: product.IsActive,
                    PricingMethod: product.PricingMethod.ToString(),
                    ProductFamilyId: product.ProductFamilyId?.Value,
                    IsBundleParent: product.IsBundle));
            }
        }
        return results.AsReadOnly();
    }
}
internal sealed class ListProductFamiliesQueryHandler(IProductFamilyRepository familyRepository)
    : IRequestHandler<ListProductFamiliesQuery, IReadOnlyList<ProductFamilyDto>>
{
    public async Task<IReadOnlyList<ProductFamilyDto>> Handle(
        ListProductFamiliesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var families = await familyRepository.FindByTenantAsync(tenantId, ct);

        return families
            .Select(f => new ProductFamilyDto(f.Id.Value, f.Name, f.Description, f.IsActive, f.SortOrder))
            .ToList()
            .AsReadOnly();
    }
}


public sealed record ProductCategoryDto(
Guid ProductCategoryId, string Name, Guid? ParentCategoryId, string Path, int Depth, int SortOrder, bool IsActive);

public sealed record TagDto(Guid TagId, string Name);

public sealed record ListProductCategoriesQuery(Guid TenantId) : IQuery<IReadOnlyList<ProductCategoryDto>>;


internal sealed class ListProductCategoriesHandler(IProductCategoryRepository repository)
    : IRequestHandler<ListProductCategoriesQuery, IReadOnlyList<ProductCategoryDto>>
{
    public async Task<IReadOnlyList<ProductCategoryDto>> Handle(ListProductCategoriesQuery query, CancellationToken ct)
    {
        var categories = await repository.GetByTenantAsync(new TenantId(query.TenantId), ct);
        return categories
            .Select(c => new ProductCategoryDto(
                c.Id.Value, c.Name, c.ParentCategoryId?.Value, c.Path, c.Depth, c.SortOrder, c.IsActive))
            .ToList();
    }
}

public sealed record ListTagsQuery(Guid TenantId) : IQuery<IReadOnlyList<TagDto>>;

internal sealed class ListTagsHandler(ITagRepository repository)
    : IRequestHandler<ListTagsQuery, IReadOnlyList<TagDto>>
{
    public async Task<IReadOnlyList<TagDto>> Handle(ListTagsQuery query, CancellationToken ct)
    {
        var tags = await repository.GetByTenantAsync(new TenantId(query.TenantId), ct);
        return tags.Select(t => new TagDto(t.Id.Value, t.Name)).ToList();
    }
}

// ── Queries ───────────────────────────────────────────────────────────────────

[Permission("Sales:ManagePriceRules")]
public sealed record ListPriceRulesQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<PriceRuleSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

[Permission("Sales:ManageDiscountSchedules")]
public sealed record ListDiscountSchedulesQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<DiscountScheduleSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Handlers ──────────────────────────────────────────────────────────────────

internal sealed class ListPriceRulesQueryHandler(IPriceRuleRepository priceRuleRepository)
    : IRequestHandler<ListPriceRulesQuery, IReadOnlyList<PriceRuleSummaryDto>>
{
    public async Task<IReadOnlyList<PriceRuleSummaryDto>> Handle(
        ListPriceRulesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var rules = await priceRuleRepository.FindActiveByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return rules
            .Select(r => new PriceRuleSummaryDto(
                r.Id.Value, r.Name, r.BusinessUnitId, r.IsActive, r.Priority, r.DiscountPercent,
                r.Conditions
                    .Select(c => new PriceRuleConditionDto(
                        c.Id.Value, c.FieldName, c.Operator.ToString(), c.Value))
                    .ToList()
                    .AsReadOnly()))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListDiscountSchedulesQueryHandler(
    IDiscountScheduleRepository discountScheduleRepository)
    : IRequestHandler<ListDiscountSchedulesQuery, IReadOnlyList<DiscountScheduleSummaryDto>>
{
    public async Task<IReadOnlyList<DiscountScheduleSummaryDto>> Handle(
        ListDiscountSchedulesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var schedules = await discountScheduleRepository.FindActiveByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return schedules
            .Select(s => new DiscountScheduleSummaryDto(
                s.Id.Value, s.Name, s.BusinessUnitId, s.IsActive, s.EffectiveFrom, s.EffectiveTo,
                s.Tiers
                    .Select(t => new DiscountScheduleTierDto(
                        t.Id.Value, t.MinQuantity, t.MaxQuantity, t.DiscountPercent))
                    .ToList()
                    .AsReadOnly()))
            .ToList()
            .AsReadOnly();
    }
}


internal sealed class GetQuotesPendingApprovalHandler(IQuoteRepository quoteRepository)
    : IRequestHandler<GetQuotesPendingApprovalQuery, IReadOnlyList<PendingApprovalQuoteDto>>
{
    public async Task<IReadOnlyList<PendingApprovalQuoteDto>> Handle(
        GetQuotesPendingApprovalQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        // FindByBusinessUnitAsync returns all quotes for the BU — filtered to
        // Issued (awaiting approval) in-memory below. No existing repository
        // method returns "Issued only" — reusing what's there rather than
        // adding a new repository method for a single query's convenience.
        var quotes = await quoteRepository.FindByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        var pending = quotes
            .Where(q => q.Status == QuoteStatus.Issued)
            .Select(q =>
            {
                var discountPercent = q.TotalDiscountPercent;
                var requiredRole = DiscountAuthority.RequiredRoleForDiscount(discountPercent);
                return new PendingApprovalQuoteDto(
                    q.Id.Value, q.QuoteNumber, q.OpportunityId, q.TotalAmount,
                    discountPercent, requiredRole, discountPercent > 10m, q.ValidUntil);
            });

        if (!string.IsNullOrWhiteSpace(query.RequiredApproverRole))
            pending = pending.Where(p => p.RequiredApproverRole == query.RequiredApproverRole);

        return pending
            .OrderByDescending(p => p.DiscountPercent)
            .ToList()
            .AsReadOnly();
    }
}


// ── GetProductDetailQuery ──────────────────────────────────────────────────────
// Single-product read for the workspace page (ProductDetail.razor). Includes
// the linked ProductBundle (if the product IS a bundle parent) so the UI can
// derive "Type: Bundle" vs "Type: Standalone" per the confirmed decision —
// derived from data, not a stored field.

public sealed record ProductDetailDto(
    Guid ProductId, string Name, string? ProductCode, bool IsActive, string PricingMethod,
    bool IsPricingMethodEditable,
    Guid? ProductFamilyId, string CurrencyCode, string UnitOfMeasure, int? WarrantyMonths,
    int Version, Guid CreatedByUserId, DateTimeOffset CreatedAt,
    Guid? LastModifiedByUserId, DateTimeOffset? LastModifiedAt,
    IReadOnlyList<ProductAttributeDto> Attributes, IReadOnlyList<ProductCostDto> CostTiers,
    ProductBundleDetailDto? Bundle,
    string LifecycleStatus = "Active",
    IReadOnlyList<TagDto>? Tags = null,
    Guid? ProductCategoryId = null,
    string? CategoryPath = null);

public sealed record ProductAttributeDto(
    Guid AttributeId, string AttributeName, string AttributeType, string? AttributeValue,
    bool IsPricingDimension, bool IsRequired, int SortOrder);

public sealed record ProductCostDto(
    Guid CostId, decimal MinQuantity, decimal? MaxQuantity, decimal UnitCost, int SortOrder);

public sealed record ProductBundleDetailDto(
    Guid BundleId, string Name, string RollUpPricingBehavior,
    IReadOnlyList<ProductBundleComponentDto> Components);

public sealed record ProductBundleComponentDto(
    Guid ComponentId, Guid ComponentProductId, string ComponentProductName,
    decimal DefaultQuantity, decimal? MinQuantity, decimal? MaxQuantity,
    bool IsRequired, bool IsPriceRolledUp, int SortOrder);

public sealed record GetProductDetailQuery(Guid TenantId, Guid ProductId)
    : IQuery<ProductDetailDto?>;

internal sealed class GetProductDetailHandler(
    IProductRepository productRepository,
    IProductBundleRepository productBundleRepository,
    IProductCategoryRepository productCategoryRepository,
    IProductTagRepository productTagRepository,
    ITagRepository tagRepository)
    : IRequestHandler<GetProductDetailQuery, ProductDetailDto?>
{
    public async Task<ProductDetailDto?> Handle(GetProductDetailQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var product = await productRepository.FindByIdAsync(new ProductId(query.ProductId), tenantId, ct);
        if (product is null) return null;

        // SingleOrDefault relies on the Session 1 unique-ParentProductId index —
        // same reasoning as CloneProductHandler.
        var bundles = await productBundleRepository.FindByParentProductAsync(product.Id, tenantId, ct);
        var bundle = bundles.SingleOrDefault();

        ProductBundleDetailDto? bundleDto = null;
        if (bundle is not null)
        {
            var componentDtos = new List<ProductBundleComponentDto>();
            foreach (var c in bundle.Components)
            {
                var componentProduct = await productRepository.FindByIdAsync(c.ComponentProductId, tenantId, ct);
                componentDtos.Add(new ProductBundleComponentDto(
                    c.Id.Value, c.ComponentProductId.Value,
                    componentProduct?.Name ?? "(deleted product)",
                    c.DefaultQuantity, c.MinQuantity, c.MaxQuantity,
                    c.IsRequired, c.IsPriceRolledUp, c.SortOrder));
            }

            bundleDto = new ProductBundleDetailDto(
                bundle.Id.Value, bundle.Name, bundle.RollUpPricingBehavior.ToString(), componentDtos);
        }

        // NEW — CategoryPath. ProductCategory stores a precomputed Path
        // directly on the aggregate (see ListProductCategoriesHandler above),
        // so this is a single lookup, not a hierarchy walk.
        string? categoryPath = null;
        if (product.ProductCategoryId is not null)
        {
            var category = await productCategoryRepository.FindByIdAsync(
                product.ProductCategoryId, tenantId, ct);
            categoryPath = category?.Path;
        }

        // NEW — Tags. Join ProductTag associations against Tag for display
        // names. Small N per product — same "no cross-context EF join"
        // reasoning already used for bundle component names above.
        var productTags = await productTagRepository.GetByProductIdAsync(product.Id, tenantId, ct);
        var tagDtos = new List<TagDto>();
        foreach (var pt in productTags)
        {
            var tag = await tagRepository.FindByIdAsync(pt.TagId, tenantId, ct);
            if (tag is not null)
                tagDtos.Add(new TagDto(tag.Id.Value, tag.Name));
        }

        return new ProductDetailDto(
            product.Id.Value, product.Name, product.ProductCode, product.IsActive,
            product.PricingMethod.ToString(), product.IsPricingMethodEditable,
            product.ProductFamilyId?.Value,
            product.CurrencyCode.ToString(), product.UnitOfMeasure, product.WarrantyMonths,
            product.Version, product.CreatedByUserId, product.CreatedAt,
            product.LastModifiedByUserId, product.LastModifiedAt,
            product.Attributes.Select(a => new ProductAttributeDto(
                a.Id.Value, a.AttributeName, a.AttributeType.ToString(), a.AttributeValue,
                a.IsPricingDimension, a.IsRequired, a.SortOrder)).ToList(),
            product.CostTiers.Select(c => new ProductCostDto(
                c.Id.Value, c.MinQuantity, c.MaxQuantity, c.UnitCost, c.SortOrder)).ToList(),
            bundleDto,
            product.LifecycleStatus.ToString(),
            tagDtos.AsReadOnly(),
            product.ProductCategoryId?.Value,
            categoryPath);
    }
}

// ── GetPriceBooksForProductQuery ───────────────────────────────────────────────
// "Price Lists" tab — which PriceBooks have an entry for this product.
// Queries SalesDbContext directly (same pattern already used elsewhere in
// this file) rather than adding a bespoke repository method for one
// read-only cross-aggregate lookup.

public sealed record ProductPriceBookEntryDto(
    Guid PriceBookId, string PriceBookName, Guid? BusinessUnitId, decimal UnitPrice, string CurrencyCode);

public sealed record GetPriceBooksForProductQuery(Guid TenantId, Guid ProductId)
    : IQuery<IReadOnlyList<ProductPriceBookEntryDto>>;
internal sealed class GetPriceBooksForProductHandler(SalesDbContext db)
    : IRequestHandler<GetPriceBooksForProductQuery, IReadOnlyList<ProductPriceBookEntryDto>>
{
    public async Task<IReadOnlyList<ProductPriceBookEntryDto>> Handle(
        GetPriceBooksForProductQuery query, CancellationToken ct)
    {
        // Same "Object must implement IConvertible" crash as
        // GetPriceBookEntriesHandler below, same shape of query (LINQ
        // SelectMany over PriceBook.Entries) — same fix: raw SQL instead
        // of asking EF to translate it.
        var schema = db.Model.GetDefaultSchema() ?? "sales";

        var sql = $@"
            SELECT pb.[Id]             AS PriceBookId,
                   pb.[Name]           AS PriceBookName,
                   pb.[BusinessUnitId] AS BusinessUnitId,
                   pe.[UnitPrice]      AS UnitPrice,
                   pe.[CurrencyCode]   AS CurrencyCode
            FROM [{schema}].[PriceBookEntries] pe
            INNER JOIN [{schema}].[PriceBooks] pb ON pb.[Id] = pe.[PriceBookId]
            WHERE pb.[TenantId] = {{0}} AND pe.[ProductId] = {{1}}";

        var results = await db.Database
            .SqlQueryRaw<ProductPriceBookEntryDto>(sql, query.TenantId, query.ProductId)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }
}
// ── GetPriceBookEntriesQuery ────────────────────────────────────────────────
// Master-detail expansion on PriceBooks.razor — the line items (Product +
// UnitPrice + CurrencyCode) for one specific PriceBook, with the product's
// display name joined in (PriceBookEntry itself only stores ProductId).
// Same "query SalesDbContext directly, no bespoke repository method" pattern
// as GetPriceBooksForProductHandler immediately above.

public sealed record PriceBookEntryDto(
    Guid EntryId, Guid ProductId, string ProductName, string? ProductCode,
    decimal UnitPrice, string CurrencyCode);

public sealed record GetPriceBookEntriesQuery(Guid TenantId, Guid PriceBookId)
    : IQuery<IReadOnlyList<PriceBookEntryDto>>;

internal sealed class GetPriceBookEntriesHandler(SalesDbContext db)
    : IRequestHandler<GetPriceBookEntriesQuery, IReadOnlyList<PriceBookEntryDto>>
{
    public async Task<IReadOnlyList<PriceBookEntryDto>> Handle(
        GetPriceBookEntriesQuery query, CancellationToken ct)
    {
        // EF LINQ over this owned-collection shape kept throwing "Object
        // must implement IConvertible" from ValueConverter.Sanitize — tried
        // a cross-aggregate .Join(), then split into two LINQ queries, then
        // dropped primary-key filtering from the LINQ predicates entirely;
        // all still hit the same crash somewhere in EF's translation. The
        // exact join (PriceBooks.Id = PriceBookEntries.PriceBookId) was
        // confirmed correct and instant directly in SSMS. Per this
        // project's own established pattern for exactly this situation —
        // "bypass EF LINQ entirely using Database.SqlQuery<T> raw
        // parameterized SQL" — this query is raw SQL, not LINQ. Schema
        // pulled from the model at runtime (never hardcoded "sales") so
        // this still works correctly under Pool-tenancy schema resolution.
        var schema = db.Model.GetDefaultSchema() ?? "sales";

        var sql = $@"
            SELECT pe.[Id]          AS EntryId,
                   pe.[ProductId]   AS ProductId,
                   p.[Name]         AS ProductName,
                   p.[ProductCode]  AS ProductCode,
                   pe.[UnitPrice]   AS UnitPrice,
                   pe.[CurrencyCode] AS CurrencyCode
            FROM [{schema}].[PriceBookEntries] pe
            INNER JOIN [{schema}].[PriceBooks] pb ON pb.[Id] = pe.[PriceBookId]
            INNER JOIN [{schema}].[Products] p ON p.[Id] = pe.[ProductId]
            WHERE pb.[TenantId] = {{0}} AND pb.[Id] = {{1}}";

        var results = await db.Database
            .SqlQueryRaw<PriceBookEntryDto>(sql, query.TenantId, query.PriceBookId)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }
}

// ── GetPriceRulesForProductQuery ───────────────────────────────────────────────
// "Related Price Rules" tab — PriceRuleCondition.FieldName/Value are free-text
// strings (see PriceRule.cs), so "rules referencing this product" means
// scanning for conditions where FieldName == "Product.Id" AND Value == this
// product's Guid as a string. No new domain concept needed — this queries
// the existing, already-confirmed-buggy-if-unvalidated FieldName/Value shape
// (see the still-open Field Name validation issue flagged earlier).

public sealed record ProductPriceRuleDto(
    Guid PriceRuleId, string Name, Guid? BusinessUnitId, decimal DiscountPercent, int Priority, bool IsActive);

public sealed record GetPriceRulesForProductQuery(Guid TenantId, Guid ProductId)
    : IQuery<IReadOnlyList<ProductPriceRuleDto>>;

internal sealed class GetPriceRulesForProductHandler(SalesDbContext db)
    : IRequestHandler<GetPriceRulesForProductQuery, IReadOnlyList<ProductPriceRuleDto>>
{
    public async Task<IReadOnlyList<ProductPriceRuleDto>> Handle(
        GetPriceRulesForProductQuery query, CancellationToken ct)
    {
        var productIdString = query.ProductId.ToString();

        // Raw-SQL bypass — the LINQ r.Conditions.Any(...) correlated subquery
        // against the owned PriceRuleConditions table crashes with the same
        // ValueConverter.Sanitize/IConvertible error already seen twice on
        // Sales/PriceBook cross-aggregate queries (v14 §9.1). Uses
        // FromSqlInterpolated against the real db.PriceRules model (keeps
        // PriceRuleId's HasConversion intact) rather than Database.SqlQuery<T>.
        var rules = await db.PriceRules
            .FromSqlInterpolated($"""
                SELECT r.*
                FROM sales.PriceRules r
                WHERE r.TenantId = {query.TenantId}
                  AND EXISTS (
                      SELECT 1 FROM sales.PriceRuleConditions c
                      WHERE c.PriceRuleId = r.Id
                        AND c.FieldName = 'Product.Id'
                        AND c.Value = {productIdString}
                  )
                """)
            .AsNoTracking()
            .ToListAsync(ct);

        return rules
            .Select(r => new ProductPriceRuleDto(
                r.Id.Value, r.Name, r.BusinessUnitId, r.DiscountPercent, r.Priority, r.IsActive))
            .ToList()
            .AsReadOnly();
    }
}

// ── GetAuditEntriesForEntityQuery ──────────────────────────────────────────────
// "Audit History" tab. NOTE — this depends on a repository method
// (IAuditEntryRepository.GetByEntityAsync) that does not exist yet anywhere
// in the codebase I've seen; only the write path (AddAsync, used by
// RecordAuditEntryCommand) was ever built. I'm defining the interface
// addition + this query handler against it, but the CONCRETE
// SqlServerAuditEntryRepository implementation still needs this method
// added — I don't have that file. This will not compile until it is.

public sealed record AuditEntrySummaryDto(
    Guid AuditEntryId, string Action, Guid ActorUserId, string ActorDisplayName,
    string ActorEmail, string? DetailsJson, DateTimeOffset OccurredAt);

public sealed record GetAuditEntriesForEntityQuery(Guid TenantId, string EntityType, Guid EntityId)
    : IQuery<IReadOnlyList<AuditEntrySummaryDto>>;

internal sealed class GetAuditEntriesForEntityHandler(
    IESEnterprise.AuditLog.Domain.Ports.Repositories.IAuditEntryRepository auditEntryRepository,
    ITenantContext tenantContext)
    : IRequestHandler<GetAuditEntriesForEntityQuery, IReadOnlyList<AuditEntrySummaryDto>>
{
    public async Task<IReadOnlyList<AuditEntrySummaryDto>> Handle(
        GetAuditEntriesForEntityQuery query, CancellationToken ct)
    {
        var entries = await auditEntryRepository.GetByEntityAsync(
            new TenantId(query.TenantId), tenantContext.CurrentTenantSlug,
            query.EntityType, query.EntityId, ct);

        return entries
            .OrderByDescending(e => e.OccurredAt)
            .Select(e => new AuditEntrySummaryDto(
                e.Id.Value, e.Action, e.ActorUserId, e.ActorDisplayName,
                e.ActorEmail, e.DetailsJson, e.OccurredAt))
            .ToList()
            .AsReadOnly();
    }
}