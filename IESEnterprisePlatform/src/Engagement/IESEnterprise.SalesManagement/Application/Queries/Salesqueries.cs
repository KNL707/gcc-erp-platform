using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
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
    DateTimeOffset CreatedAt);

public sealed record QuoteLineDto(
    Guid Id,
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId,
    string? AppliedPricingMethod,
    decimal? ListUnitPrice);

public sealed record QuoteDetailDto(
    Guid Id,
    string QuoteNumber,
    string Status,
    decimal TotalAmount,
    decimal TotalDiscountPercent,
    IReadOnlyList<QuoteLineDto> Lines);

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

public sealed record ProductSummaryDto(
    Guid ProductId,
    string Name,
    string? ProductCode,
    bool IsActive,
    string PricingMethod,
    Guid? ProductFamilyId);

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
    Guid OpportunityId,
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
            quote.TotalAmount, quote.TotalDiscountPercent,
            quote.Lines
                .Select(l => new QuoteLineDto(
                    l.Id, l.Description, l.Quantity, l.UnitPrice,
                    l.ProductId, l.AppliedPricingMethod, l.ListUnitPrice))
                .ToList()
                .AsReadOnly());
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
                q.TotalAmount, DateTimeOffset.UtcNow))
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
                q.TotalAmount, DateTimeOffset.UtcNow))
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

internal sealed class ListProductsQueryHandler(IProductRepository productRepository)
    : IRequestHandler<ListProductsQuery, IReadOnlyList<ProductSummaryDto>>
{
    public async Task<IReadOnlyList<ProductSummaryDto>> Handle(
        ListProductsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var products = await productRepository.FindByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return products
            .Select(p => new ProductSummaryDto(
                p.Id.Value, p.Name, p.ProductCode, p.IsActive,
                p.PricingMethod.ToString(), p.ProductFamilyId?.Value))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListProductsByTenantQueryHandler(IProductRepository productRepository)
    : IRequestHandler<ListProductsByTenantQuery, IReadOnlyList<ProductSummaryDto>>
{
    public async Task<IReadOnlyList<ProductSummaryDto>> Handle(
        ListProductsByTenantQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var products = await productRepository.FindByTenantAsync(tenantId, ct);

        return products
            .Select(p => new ProductSummaryDto(
                p.Id.Value, p.Name, p.ProductCode, p.IsActive,
                p.PricingMethod.ToString(), p.ProductFamilyId?.Value))
            .ToList()
            .AsReadOnly();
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