# Approve role fix + standalone SalesOrder

## 1. Duplicate types (required local edit)

`ApproverRoleResolver.cs` now owns `DiscountAuthority` + `ApproverRoleResolver`.

In `Application/Commands/SalesCommands.cs` **delete** the old blocks:

- `internal static class DiscountAuthority { ... }`
- `public static class ApproverRoleResolver { ... }`

Leave `ApproveQuoteHandler` and everything else. It still calls `ApproverRoleResolver` / `DiscountAuthority` in the same namespace.

## 2. Approve endpoint (local one-liner)

In `SalesEndpoints.cs` approve handler, replace role resolution with:

```csharp
var approverRole = ApproverRoleResolver.ResolveFromPrincipal(http.User);
```

(instead of `FindAll("role")` only).

## 3. Standalone order API

`POST /api/sales/orders` body:

```json
{
  "tenantId": "...",
  "businessUnitId": "...",
  "orderNumber": null,
  "accountId": null,
  "baseCurrencyCode": "AED",
  "lines": [
    { "description": "Consulting", "quantity": 1, "unitPrice": 1000 }
  ]
}
```

## 4. Quote ValidUntil

Your quote shows Valid Until **15/01/2026** passed — fix date or re-issue after extending validity before accept.
