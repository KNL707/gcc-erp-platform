# CRITICAL — Quote.cs restore (SLS-03)

During remote apply, `Quote.cs` was briefly overwritten with a placeholder. **Restore it locally before building.**

## Restore from last good commit on this branch history

```bash
cd IESEnterprisePlatform
git fetch origin
# Last known good Quote.cs blob on mainline before SLS-03 edits:
git checkout 75b64ac3d4e39f3101fdfac23bcd6b6803a79332 -- \
  src/Engagement/IESEnterprise.SalesManagement/Domain/Aggregates/Quote.cs
```

Then mark the two types as `partial` (required for `Quote.TaxCurrency.cs`):

1. `public sealed class QuoteLine` → `public sealed partial class QuoteLine`
2. `public sealed class Quote` → `public sealed partial class Quote`

`Quote.TaxCurrency.cs` is already on `feature/sls-quote-to-cash` and adds:

- Line tax fields + `ApplyTaxSnapshot` / `TaxSnapshot` view
- `BaseCurrencyCode`, `ExchangeRate`, `SetCurrencyContext`

## Verify

```bash
git diff --stat HEAD -- src/Engagement/IESEnterprise.SalesManagement/Domain/Aggregates/Quote.cs
# should show only the two `partial` keywords vs 75b64ac
dotnet build src/Engagement/IESEnterprise.SalesManagement/IESEnterprise.SalesManagement.csproj
```

## Already delivered (safe on branch)

- Money scale (SharedKernel)
- TaxSnapshot VO
- Account.TaxRegistrationNumber + EF map + CRM migration
- Sales migration for tax/currency columns
- Quote.TaxCurrency.cs partial
- QuoteCurrencyAndTaxConfiguration.cs (fold into QuoteConfiguration if OwnsMany conflicts)
- MoneyScaleTests (may need SalesManagement project reference for TaxSnapshot tests — or split)
