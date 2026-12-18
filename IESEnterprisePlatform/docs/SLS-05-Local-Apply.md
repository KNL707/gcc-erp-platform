# SLS-05 Local Apply — Pricing Simulation

**Branch files (already pushed):**

- `Application/Queries/PricingSimulationQueries.cs`
- `Api/Endpoints/SalesPricingSimulationEndpoints.cs`

## 1. Wire endpoint (one line)

In `SalesEndpoints.MapSalesEndpoints`, after `var group = app.MapGroup("/api/sales")...`:

```csharp
group.MapSalesPricingSimulationEndpoints();
```

Requires:

```csharp
// already in same namespace IESEnterprise.Api.Endpoints — no extra using if file is in Endpoints/
```

## 2. API contract

`POST /api/sales/pricing/simulate`

```json
{
  "tenantId": "...",
  "businessUnitId": "...",
  "productId": "...",
  "priceBookId": "...",
  "quantity": 1,
  "currencyCode": "AED",
  "additionalDiscountPercent": 5,
  "vatRatePercent": 5,
  "taxJurisdiction": "AE",
  "includeSensitiveCommercials": false
}
```

Response includes list/unit/extended (currency-scaled), tax, gross, margin floor outcome, `requiredApproverRole`.  
`unitCost` / `marginPercent` are **null** unless `includeSensitiveCommercials: true` (Rule 5.53).

## 3. QuoteWorkspace (optional UI)

After product pick, call simulate and show KPI chips:

- Extended / Tax / Gross  
- Required approver role  
- Margin floor warning when `marginFloorAllowed == false`

ApiClient snippet:

```csharp
public async Task<QuoteLinePricingSimulationDto?> SimulateQuoteLinePricingAsync(
    string bearer, string tenantSlug, SimulateQuoteLinePricingApiRequest body, CancellationToken ct = default)
{
    // POST api/sales/pricing/simulate with existing authenticated client pattern
}
```

Mirror DTO on Web side (same property names) or share via a contracts package later.

## 4. Cost-Plus note

`CostPlusStrategy` still throws until Product markup field exists — simulation of CostPlus products will return 400 with domain message. List pricing works end-to-end.

## 5. Quote detail tax rollup (later)

Sum `TaxAmount` on lines when present; not required for SLS-05 DoD.
