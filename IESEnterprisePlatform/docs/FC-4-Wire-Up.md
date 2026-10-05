# FC-4 API wire-up

## Program.cs (one line)

After `app.MapSalesEndpoints();` (and ideally after stage-probability map):

```csharp
app.MapSalesCurrencyEndpoints(); // FC-4
```

## Routes

| Method | Path | Notes |
|--------|------|--------|
| GET | `/api/sales/reporting-currency?tenantId=` | `{ currencyCode, updatedAt }` |
| PUT | `/api/sales/reporting-currency` | `{ tenantId, currencyCode, updatedByUserId? }` |
| GET | `/api/sales/exchange-rates?tenantId=` | list |
| PUT | `/api/sales/exchange-rates` | `{ tenantId, fromCurrency, toCurrency, rate, effectiveDate, updatedByUserId? }` |
