# SLS-04 Local Apply Notes

**Branch tip includes:** `ApproverRoleResolver`, `MarginFloorEvaluator`, `QuoteRejectionReason`, updated `RejectQuoteCommand`, DI registration.

**Also on branch:** `Quote.TaxCurrency.cs` **deleted** — fixes CS0229 if you still had the partial + inlined tax fields.

## 1. Pull & confirm CS0229 gone

```bash
git pull
# Quote.cs should be the only definition of TaxRate / BaseCurrencyCode / etc.
```

## 2. CRM TRN migration (schema = `crm`)

```bash
dotnet ef database update --project src/Engagement/IESEnterprise.CustomerRelationship --context CrmDbContext
# or apply 20261216180000_AddAccountTaxRegistrationNumber
```

Sales tax/currency migration: `20261216180100_AddQuoteTaxSnapshotAndCurrency` (schema `sales`).

## 3. Wire margin check into IssueQuoteCommand (required for floor enforcement)

In `IssueQuoteCommandHandler` (SalesCommands.cs), inject `MarginFloorEvaluator` and **before** `quote.Issue()`:

```csharp
// costTotal: sum of known line costs when product cost is available; null if unknown
decimal? costTotal = null; // TODO: resolve from ProductCost / PriceBookEntry when wired
_marginFloor.EnsureAllowed(quote.CustomerTotal, costTotal);
quote.Issue();
```

Until cost is resolved, evaluator **allows** issue (unknown cost ≠ fail).

## 4. Approve path uses ApproverRoleResolver (recommended)

In `ApproveQuoteCommandHandler`:

```csharp
var required = _roleResolver.ResolveRequiredRoleForDiscount(quote.TotalDiscountPercent);
if (!_roleResolver.RoleSatisfies(command.ApproverRole, required))
    throw new SalesDomainException(
        $"Approver role '{command.ApproverRole}' cannot accept discount {quote.TotalDiscountPercent}% (requires {required}).");

quote.Approve(..., requiredApproverRole: required);
```

Optional domain alias (ADR-024 naming) — add next to `Approve` in Quote.cs **locally**:

```csharp
/// <summary>Commercial acceptance alias for Approve (ADR-024).</summary>
public void Accept(
    Guid actorId, string actorName, string actorRole,
    decimal maxDiscountPercent, bool triggeredByDiscountThreshold, string requiredApproverRole)
    => Approve(actorId, actorName, actorRole, maxDiscountPercent, triggeredByDiscountThreshold, requiredApproverRole);
```

## 5. API reject body

Reject endpoint must send `ReasonCode` (enum) + optional `Notes` instead of free-text-only `Reason`.

## 6. Config sample

```json
"Sales": {
  "MarginFloor": {
    "Enabled": true,
    "MinimumMarginPercent": 10
  }
}
```

## 7. appsettings note

Long files: apply patches locally; agent will supply snippets rather than full-file rewrites.
