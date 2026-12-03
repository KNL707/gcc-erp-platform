# P2-07 — Bundle pricing rules + context

## Finding
`AddBundleToQuoteHandler` in `SalesCommands.cs` calls:

```csharp
pricingEngine.Calculate(parentProduct, parentEntry, command.Quantity);
pricingEngine.Calculate(childProduct, childEntry, childQuantity);
```

without `applicableRules` or `ruleFields`. `AddQuoteLineHandler` already passes them.

## Required change (same file, ~lines 1544–1644)

1. Inject `IPriceRuleRepository priceRuleRepository` into `AddBundleToQuoteHandler`.
2. Before parent pricing, load rules and build context:

```csharp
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
};

var parentResult = pricingEngine.Calculate(
    parentProduct, parentEntry, command.Quantity, context, applicableRules, RuleFieldsFor(parentProduct));

// inside the component loop:
var childResult = pricingEngine.Calculate(
    childProduct, childEntry, childQuantity, context, applicableRules, RuleFieldsFor(childProduct));
```

Mirror the ruleFields keys used by `AddQuoteLineHandler` exactly if they differ slightly.

## Status
Code change not auto-applied to the 73KB `SalesCommands.cs` in this push (tool response truncated the full file). Apply the patch above manually or in the next commit.
