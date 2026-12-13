using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.Services;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── AddBundleToQuoteCommand (P2-07: pricing rules/context on parent + children) ─

[Permission("Quote:Create")]
public sealed record AddBundleToQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    Guid ProductBundleId,
    Guid PriceBookId,
    int Quantity,
    IReadOnlyList<Guid>? SelectedOptionalComponentIds = null,
    string? GroupName = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddBundleToQuoteHandler(
    IQuoteRepository quoteRepository,
    IProductRepository productRepository,
    IPriceBookRepository priceBookRepository,
    IProductBundleRepository productBundleRepository,
    IPriceRuleRepository priceRuleRepository,
    PricingEngine pricingEngine,
    IESEnterprise.Platform.SharedKernel.Provenance.IWriteProvenanceAccessor provenance) : IRequestHandler<AddBundleToQuoteCommand, Unit>
{
    public async Task<Unit> Handle(AddBundleToQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);
        var linesBefore = quote.Lines.Count;

        var bundleId = new ProductBundleId(command.ProductBundleId);
        var bundle = await productBundleRepository.FindByIdAsync(bundleId, tenantId, ct)
            ?? throw new SalesDomainException($"ProductBundle '{command.ProductBundleId}' was not found.");

        if (bundle.RollUpPricingBehavior == RollUpPricingBehavior.Custom)
            throw new SalesDomainException(
                "RollUpPricingBehavior.Custom is not implemented — no calculation rule exists for " +
                "it yet. Use Sum or ParentPriceOnly, or define what Custom actually means before " +
                "this bundle can be added to a quote.");

        var priceBookId = new PriceBookId(command.PriceBookId);
        var priceBook = await priceBookRepository.FindByIdAsync(priceBookId, tenantId, ct)
            ?? throw new SalesDomainException($"PriceBook '{command.PriceBookId}' was not found.");

        // P2-07: same rules + context path as AddQuoteLineHandler
        var applicableRules = await priceRuleRepository.FindActiveByBusinessUnitAsync(
            command.BusinessUnitId, tenantId, ct);

        var context = new PricingLineContext(
            quote.Lines.ToDictionary(l => l.ProductId ?? Guid.Empty, l => l.LineTotal));

        Dictionary<string, string> RuleFieldsFor(Product product) => new()
        {
            ["Product.Id"] = product.Id.Value.ToString(),
            ["Product.FamilyId"] = product.ProductFamilyId?.Value.ToString() ?? string.Empty,
            ["Product.PricingMethod"] = product.PricingMethod.ToString(),
            ["Quote.OpportunityId"] = quote.OpportunityId?.ToString() ?? string.Empty,
            ["Quote.BusinessUnitId"] = quote.BusinessUnitId.ToString()
        };

        // ── Parent line (declare product/entry BEFORE Calculate) ─────────────
        var parentProduct = await productRepository.FindByIdAsync(bundle.ParentProductId, tenantId, ct)
            ?? throw new SalesDomainException(
                $"Bundle '{command.ProductBundleId}' parent Product '{bundle.ParentProductId.Value}' was not found.");

        var parentEntry = priceBook.FindEntryFor(bundle.ParentProductId)
            ?? throw new SalesDomainException(
                $"Bundle parent Product '{bundle.ParentProductId.Value}' has no entry in PriceBook " +
                $"'{command.PriceBookId}'.");

        var parentResult = pricingEngine.Calculate(
            parentProduct, parentEntry, command.Quantity, context, applicableRules, RuleFieldsFor(parentProduct));

        Guid? groupId = null;
        if (!string.IsNullOrWhiteSpace(command.GroupName))
            groupId = quote.AddGroup(command.GroupName).Id;

        var parentLineId = quote.AddBundleAwareLine(
            parentProduct.Name, command.Quantity, parentResult.UnitPrice,
            bundle.ParentProductId.Value, parentResult.AppliedMethod.ToString(), parentEntry.Id.Value,
            parentResult.ListUnitPrice, parentQuoteLineId: null, quoteLineGroupId: groupId);

        // ── Child lines ──────────────────────────────────────────────────────
        var selected = command.SelectedOptionalComponentIds ?? [];
        var componentsToInclude = bundle.Components
            .Where(c => c.IsRequired || selected.Contains(c.Id.Value))
            .ToList();

        foreach (var component in componentsToInclude)
        {
            var childProduct = await productRepository.FindByIdAsync(component.ComponentProductId, tenantId, ct);
            if (childProduct is null)
            {
                throw new SalesDomainException(
                    $"Bundle component Product '{component.ComponentProductId.Value}' was not found.");
            }

            var childEntry = priceBook.FindEntryFor(component.ComponentProductId);
            if (childEntry is null)
            {
                throw new SalesDomainException(
                    $"Bundle component Product '{component.ComponentProductId.Value}' has no entry in " +
                    $"PriceBook '{command.PriceBookId}'.");
            }

            var childQuantity = component.DefaultQuantity * command.Quantity;

            // FLAG: ProductBundleComponent.DefaultQuantity is decimal; QuoteLine.Quantity is int.
            // Truncation is intentional until QuoteLine.Quantity becomes decimal.
            var childResult = pricingEngine.Calculate(
                childProduct, childEntry, childQuantity, context, applicableRules, RuleFieldsFor(childProduct));

            var childUnitPrice = bundle.RollUpPricingBehavior == RollUpPricingBehavior.ParentPriceOnly
                ? 0m
                : childResult.UnitPrice;

            quote.AddBundleAwareLine(
                childProduct.Name, (int)childQuantity, childUnitPrice,
                component.ComponentProductId.Value, childResult.AppliedMethod.ToString(),
                childEntry.Id.Value, childResult.ListUnitPrice,
                parentQuoteLineId: parentLineId, quoteLineGroupId: groupId);
        }

        quote.StampLinesSince(linesBefore, provenance.Current);
        await quoteRepository.UpdateAsync(quote, ct);

        provenance.Touch("Quote", quote.Id.Value, "Quote.BundleAdded");
        foreach (var l in quote.Lines.Skip(linesBefore))
            provenance.Touch("QuoteLine", l.Id, "QuoteLine.Added");
        return Unit.Value;
    }
}
