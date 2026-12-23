# CM-12 extras APPLY

## Pushed
- `FindByParentCustomerIdAsync` on repository
- `CustomerHierarchyAndExposureQueries.cs`
- `CustomerCm12Endpoints` (hierarchy, exposure, merge)
- `ApiClient.CustomerWorkspaceExtras.cs`

## Local required
1. **CustomerDetailDto** — add `LegalNameAr`, `PreferredLanguage`, `ParentCustomerId`, `MergedIntoCustomerId` to record + `GetCustomerDetailHandler` mapping (see `artifacts/cm-12-customer-ui/extras/CustomerQueries.Extended.cs`).
2. **API host** — `app.MapCustomerCm12Endpoints();` next to existing customer maps.
3. **Workspace UI** — apply `artifacts/cm-12-customer-ui/extras/CustomerWorkspace.Extras.snippet.razor`
4. **CRM** — expose consent list + custom field values endpoints; client snippet in extras.

## Exposure definition
Sum of `GrandTotal` on SalesOrders with Status Confirmed or Fulfilled and matching CustomerId.
