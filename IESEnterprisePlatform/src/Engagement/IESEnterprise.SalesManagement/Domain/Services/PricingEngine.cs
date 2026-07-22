using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Services;

/// <summary>
/// Result of a pricing calculation.
///
/// Session 4 ADDITION: ListUnitPrice — the strategy's raw output BEFORE any
/// PriceRule discount is applied by PricingEngine.Calculate(). Threaded
/// through to QuoteLine so Quote.TotalDiscountPercent can be computed
/// server-side, closing the gap where ApproveQuoteCommand previously trusted
/// a caller-supplied discount% instead of the Quote's real data.
/// </summary>
public sealed record PricingResult(
    decimal UnitPrice,
    decimal ExtendedPrice,
    PricingMethod AppliedMethod,
    decimal ListUnitPrice,
    string? Notes = null);

public sealed record PricingLineContext(
    IReadOnlyDictionary<Guid, decimal> OtherLineExtendedPricesByProductId);

public interface IPricingStrategy
{
    PricingMethod Method { get; }

    PricingResult Calculate(
        Product product,
        PriceBookEntry priceBookEntry,
        decimal quantity,
        PricingLineContext? context);
}

public sealed class PricingEngine(IEnumerable<IPricingStrategy> strategies)
{
    private readonly Dictionary<PricingMethod, IPricingStrategy> _strategies =
        strategies.ToDictionary(s => s.Method);

    /// <summary>
    /// Calculates the base price via the Product's configured PricingMethod
    /// strategy, then — if applicableRules is supplied — evaluates PriceRules
    /// in priority order and applies the FIRST match's discount on top.
    /// ListUnitPrice on the returned result ALWAYS reflects the strategy's
    /// raw output, never the rule-adjusted number — this is what
    /// Quote.TotalDiscountPercent compares against later.
    /// </summary>
    public PricingResult Calculate(
        Product product,
        PriceBookEntry priceBookEntry,
        decimal quantity,
        PricingLineContext? context = null,
        IReadOnlyList<PriceRule>? applicableRules = null,
        IReadOnlyDictionary<string, string>? ruleFields = null)
    {
        if (priceBookEntry.ProductId != product.Id)
            throw new SalesDomainException(
                $"PriceBookEntry {priceBookEntry.Id.Value} does not belong to Product {product.Id.Value}.");

        if (!_strategies.TryGetValue(product.PricingMethod, out var strategy))
            throw new SalesDomainException(
                $"No pricing strategy registered for method '{product.PricingMethod}' " +
                $"(Product {product.Id.Value}).");

        var baseResult = strategy.Calculate(product, priceBookEntry, quantity, context);

        if (applicableRules is null || applicableRules.Count == 0 || ruleFields is null)
            return baseResult;

        var matchedRule = applicableRules.FirstOrDefault(r => r.MatchesAll(ruleFields));
        if (matchedRule is null)
            return baseResult;

        var multiplier = 1m - (matchedRule.DiscountPercent / 100m);

        // ListUnitPrice deliberately NOT included in this `with` — it must
        // stay equal to baseResult.ListUnitPrice, the pre-rule value.
        return baseResult with
        {
            UnitPrice = baseResult.UnitPrice * multiplier,
            ExtendedPrice = baseResult.ExtendedPrice * multiplier,
            Notes = string.IsNullOrEmpty(baseResult.Notes)
                ? $"PriceRule '{matchedRule.Name}' applied {matchedRule.DiscountPercent:0.##}% discount"
                : $"{baseResult.Notes} | PriceRule '{matchedRule.Name}' applied {matchedRule.DiscountPercent:0.##}% discount"
        };
    }
}

// ============================================================================
// Strategies — ListUnitPrice populated in every return statement.
// ============================================================================

public sealed class ListPriceStrategy : IPricingStrategy
{
    public PricingMethod Method => PricingMethod.List;

    public PricingResult Calculate(
        Product product, PriceBookEntry priceBookEntry, decimal quantity, PricingLineContext? context)
    {
        var unitPrice = priceBookEntry.UnitPrice;
        return new PricingResult(unitPrice, unitPrice * quantity, Method, ListUnitPrice: unitPrice);
    }
}

public sealed class PercentOfTotalStrategy : IPricingStrategy
{
    public PricingMethod Method => PricingMethod.PercentOfTotal;

    public PricingResult Calculate(
        Product product, PriceBookEntry priceBookEntry, decimal quantity, PricingLineContext? context)
    {
        if (product.PercentOfTotalRate is not decimal rate)
            throw new SalesDomainException(
                $"Product {product.Id.Value} is configured for PercentOfTotal pricing but has no PercentOfTotalRate.");

        var basis = context?.OtherLineExtendedPricesByProductId.Values.Sum() ?? 0m;
        var extended = basis * (rate / 100m);
        var unitPrice = quantity == 0 ? 0m : extended / quantity;

        return new PricingResult(
            unitPrice, extended, Method, ListUnitPrice: unitPrice,
            Notes: $"{rate:0.##}% of {product.PercentOfTotalBase} basis ({basis:0.00})");
    }
}

public sealed class BlockPriceStrategy : IPricingStrategy
{
    public PricingMethod Method => PricingMethod.Block;

    public PricingResult Calculate(
        Product product, PriceBookEntry priceBookEntry, decimal quantity, PricingLineContext? context)
    {
        throw new SalesDomainException(
            $"Block pricing is not yet implemented for Product {product.Id.Value}: " +
            "no tiered-price data source exists on the domain model. " +
            "ProductCost/_costTiers is Cost-Plus-only (see Product.cs). " +
            "A Block-specific tier collection (min/max quantity -> price, " +
            "distinct from ProductCost's min/max quantity -> COST) needs to be " +
            "added before this strategy can run.");
    }
}

public sealed class CostPlusStrategy : IPricingStrategy
{
    public PricingMethod Method => PricingMethod.CostPlus;

    public PricingResult Calculate(
        Product product, PriceBookEntry priceBookEntry, decimal quantity, PricingLineContext? context)
    {
        var tier = product.CostTiers.FirstOrDefault(t => t.AppliesTo(quantity, DateTimeOffset.UtcNow));
        if (tier is null)
            throw new SalesDomainException(
                $"No applicable ProductCost tier found for Product {product.Id.Value} at quantity {quantity}.");

        throw new SalesDomainException(
            $"Cost Plus pricing found a cost tier (UnitCost={tier.UnitCost:0.00}) for Product " +
            $"{product.Id.Value}, but cannot complete the calculation: no markup/margin percentage " +
            "field exists on Product. Cost Plus = cost + markup — only the cost half is modeled.");
    }
}

public sealed class AttributeBasedStrategy : IPricingStrategy
{
    public PricingMethod Method => PricingMethod.AttributeBased;

    public PricingResult Calculate(
        Product product, PriceBookEntry priceBookEntry, decimal quantity, PricingLineContext? context)
    {
        var dimensions = product.Attributes.Where(a => a.IsPricingDimension).ToList();
        if (dimensions.Count == 0)
            throw new SalesDomainException(
                $"Product {product.Id.Value} is configured for AttributeBased pricing but has " +
                "no attributes marked IsPricingDimension.");

        throw new SalesDomainException(
            $"AttributeBased pricing found {dimensions.Count} pricing-dimension attribute(s) for " +
            $"Product {product.Id.Value} (e.g. '{dimensions[0].AttributeName}' = " +
            $"'{dimensions[0].AttributeValue}'), but cannot complete the calculation: " +
            "ProductAttribute has no price-delta-per-value data.");
    }
}