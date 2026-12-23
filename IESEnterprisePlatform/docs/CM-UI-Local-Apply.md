# CM UI — local apply

## Pages
- `/sales/settings` — SalesSettings.razor (tenant defaults, lookups seed, payment terms)
- Existing `/sales/customers` and `/sales/customers/{id}` unchanged

## ApiClient
- `ApiClient.SalesSettings.cs` (partial) — settings + promote client methods

## Nav (MainLayout.razor)
Under **Sales** (IsAdmin || IsSalesManager preferred), add:

```razor
<RadzenPanelMenuItem Text="Commercial settings" Icon="tune" Path="/sales/settings" />
```

e.g. inside Pricing Setup or next to Customers.

## API prerequisite
```csharp
app.MapSalesSettingsEndpoints();
```

And promote route if missing:
`POST /api/sales/customers/promote-from-account`

## Permissions
User needs `SalesSettings:Read` / `Manage` for settings page to succeed against API.
