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
    bool IsLost,
    // FC-0 trailing fields (rule 5.38 — named args at call sites)
    int? ReadinessScore = null,
    string? PurchaseLikelihood = null);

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
    Guid? QuoteLineGroupId = null);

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
    Guid? PriceBookId = null);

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
                            l.ParentQuoteLineId, l.QuoteLineGroupId))
                        .ToList()
                        .AsReadOnly(),
                    quote.OpportunityId,
                    quote.Notes,
                    quote.ValidUntil,
                    quote.PriceBookId);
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
                r.IsOpen, r.IsWon, r.IsLost,
                ReadinessScore: r.ReadinessScore,
                PurchaseLikelihood: r.PurchaseLikelihood))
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
        public int? ReadinessScore { get; set; }
        public string? PurchaseLikelihood { get; set; }
    }
}
