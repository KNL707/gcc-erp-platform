using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.Services;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Queries;

/// <summary>
/// Read-only CPQ line simulation for Quote Workspace KPIs (SLS-05).
/// Does not persist anything.
/// </summary>
public sealed record SimulateQuoteLinePricingQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductId,
    Guid PriceBookId,
    decimal Quantity,
    string? CurrencyCode = null,
    decimal? AdditionalDiscountPercent = null,
    decimal? VatRatePercent = null,
    string? TaxJurisdiction = null,
    /// <summary>When true, UnitCost and MarginPercent are returned (Rule 5.53).</summary>
    bool IncludeSensitiveCommercials = false) : IRequest<QuoteLinePricingSimulationDto>;

public sealed record QuoteLinePricingSimulationDto(
    Guid ProductId,
    Guid PriceBookId,
    Guid? PriceBookEntryId,
    string CurrencyCode,
    decimal Quantity,
    decimal ListUnitPrice,
    decimal UnitPrice,
    decimal ExtendedPrice,
    decimal? DiscountPercent,
    decimal? TaxRate,
    decimal? TaxAmount,
    decimal? GrossWithTax,
    string? TaxJurisdiction,
    decimal? UnitCost,
    decimal? MarginPercent,
    bool MarginFloorAllowed,
    decimal MarginFloorPercent,
    string? MarginBlockReason,
    string RequiredApproverRole,
    string? PricingNotes,
    string AppliedPricingMethod);

internal sealed class SimulateQuoteLinePricingQueryHandler(
    IProductRepository productRepository,
    IPriceBookRepository priceBookRepository,
    PricingEngine pricingEngine,
    MarginFloorEvaluator marginFloorEvaluator,
    ApproverRoleResolver approverRoleResolver)
    : IRequestHandler<SimulateQuoteLinePricingQuery, QuoteLinePricingSimulationDto>
{
    public async Task<QuoteLinePricingSimulationDto> Handle(
        SimulateQuoteLinePricingQuery query,
        CancellationToken ct)
    {
        if (query.Quantity <= 0)
            throw new SalesDomainException("Quantity must be greater than zero.");

        var tenantId = new TenantId(query.TenantId);
        var product = await productRepository.FindByIdAsync(new ProductId(query.ProductId), tenantId, ct)
            ?? throw new SalesDomainException($"Product '{query.ProductId}' not found.");

        var priceBook = await priceBookRepository.FindByIdAsync(new PriceBookId(query.PriceBookId), tenantId, ct)
            ?? throw new SalesDomainException($"PriceBook '{query.PriceBookId}' not found.");

        if (priceBook.BusinessUnitId is Guid pbu && pbu != query.BusinessUnitId)
            throw new SalesDomainException("PriceBook is not visible to the requested business unit.");

        var entry = priceBook.FindEntryFor(product.Id)
            ?? throw new SalesDomainException(
                $"Product '{query.ProductId}' has no entry in PriceBook '{query.PriceBookId}'.");

        var result = pricingEngine.Calculate(product, entry, query.Quantity);

        var currency = !string.IsNullOrWhiteSpace(query.CurrencyCode)
            ? query.CurrencyCode.Trim().ToUpperInvariant()
            : entry.CurrencyCode.Code;

        // Enforce GCC scale on money outputs (Rule 5.49).
        var listUnit = Money.RoundForCurrency(result.ListUnitPrice, currency);
        var unit = Money.RoundForCurrency(result.UnitPrice, currency);
        var extended = Money.RoundForCurrency(result.ExtendedPrice, currency);

        decimal? discountPercent = query.AdditionalDiscountPercent;
        if (discountPercent is decimal d)
        {
            if (d < 0m || d > 100m)
                throw new SalesDomainException("AdditionalDiscountPercent must be between 0 and 100.");
            unit = Money.RoundForCurrency(unit * (1m - d / 100m), currency);
            extended = Money.RoundForCurrency(unit * query.Quantity, currency);
        }
        else if (listUnit > 0m && unit < listUnit)
        {
            discountPercent = Math.Round((1m - unit / listUnit) * 100m, 2);
        }

        decimal? taxAmount = null;
        decimal? taxRate = query.VatRatePercent;
        string? jurisdiction = query.TaxJurisdiction?.Trim();
        if (taxRate is decimal rate && rate >= 0m)
        {
            var snap = TaxSnapshot.FromNet(
                extended,
                rate,
                string.IsNullOrWhiteSpace(jurisdiction) ? "AE" : jurisdiction!,
                currency);
            taxAmount = snap.TaxAmount;
            jurisdiction = snap.Jurisdiction;
        }

        var gross = taxAmount is decimal t
            ? Money.RoundForCurrency(extended + t, currency)
            : extended;

        // Cost from first applicable ProductCost tier when present.
        decimal? unitCost = null;
        decimal? costTotal = null;
        var costTier = product.CostTiers;
        if (costTier is { Count: > 0 })
        {
            var tier = costTier.FirstOrDefault(c => c.AppliesTo(query.Quantity, DateTimeOffset.UtcNow));
            if (tier is not null)
            {
                unitCost = Money.RoundForCurrency(tier.UnitCost, currency);
                costTotal = Money.RoundForCurrency(tier.UnitCost * query.Quantity, currency);
            }
        }

        var floor = marginFloorEvaluator.Evaluate(extended, costTotal);
        var marginPct = floor.EffectiveMarginPercent;

        var effectiveDiscount = discountPercent ?? 0m;
        var requiredRole = approverRoleResolver.ResolveRequiredRoleForDiscount(effectiveDiscount);

        // Rule 5.53 — redact cost/margin unless caller opted in with permission context.
        if (!query.IncludeSensitiveCommercials)
        {
            unitCost = null;
            marginPct = null;
        }

        return new QuoteLinePricingSimulationDto(
            ProductId: query.ProductId,
            PriceBookId: query.PriceBookId,
            PriceBookEntryId: entry.Id.Value,
            CurrencyCode: currency,
            Quantity: query.Quantity,
            ListUnitPrice: listUnit,
            UnitPrice: unit,
            ExtendedPrice: extended,
            DiscountPercent: discountPercent,
            TaxRate: taxRate,
            TaxAmount: taxAmount,
            GrossWithTax: gross,
            TaxJurisdiction: jurisdiction,
            UnitCost: unitCost,
            MarginPercent: marginPct,
            MarginFloorAllowed: floor.IsAllowed,
            MarginFloorPercent: floor.FloorPercent,
            MarginBlockReason: floor.BlockReason,
            RequiredApproverRole: requiredRole,
            PricingNotes: result.Notes,
            AppliedPricingMethod: result.AppliedMethod.ToString());
    }
}
