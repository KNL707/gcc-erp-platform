# Customer workspace full edit + dropdowns

## Artifacts to copy
- `CustomerWorkspace.UX.razor` → Web `Components/Pages/Sales/CustomerWorkspace.razor`
- `ApiClient.CustomerWorkspaceEdit.cs` (on branch)
- `CustomerWorkspaceEditEndpoints.cs` (on branch)
- `SetCustomerCreditClassCommand.cs` (on branch)

## Wire
```csharp
app.MapCustomerWorkspaceEditEndpoints();
```

Also expand `UpdateCustomerCommand` with `LegalNameAr` + `PreferredLanguage` and pass them into `customer.UpdateProfile(...)`.

Commercial dropdowns load from the same CM-12 APIs as Sales commercial settings (lookups + payment terms).
