# CM-13 — Promote UI + credit hold UI/API

## API
```csharp
app.MapCustomerCmEndpoints();
app.MapSalesSettingsEndpoints();
```

Routes:
- POST `/api/sales/customers/promote-from-account`
- PUT `/api/sales/customers/{id}/credit-hold`
- PUT `/api/sales/customers/{id}/credit-hold/release`
- PUT `/api/sales/customers/{id}/credit-limit`

## DTO
`CustomerDetailDto` / `CustomerSummaryDto` now include `CreditHold` (+ detail fields).

## UI (pull branch)
- AccountDetail: Promote to Customer button
- CustomerWorkspace: Place / Release credit hold

## Permissions seed
`Customer:ManageCredit`, `Customer:Create`, `SalesSettings:Manage`
