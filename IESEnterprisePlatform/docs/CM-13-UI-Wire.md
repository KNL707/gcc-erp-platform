# CM-13 UI wire steps

## 1. Program.cs / MapSales*
```csharp
app.MapCustomerCmEndpoints();
```

## 2. AccountDetail.razor
Add Promote button (see AccountDetail.Promote.snippet.razor).
Requires `Api.PromoteAccountToCustomerAsync` from ApiClient.SalesSettings.cs.

## 3. CustomerWorkspace.razor
1. Status line: show CreditHold badge when `_customer.CreditHold`.
2. Insert credit hold card (snippet).
3. `@code` members:
```csharp
private bool _creditBusy;
private bool _showHold;
private string _holdReason = "";

private void OpenHoldDialog() { _holdReason = ""; _showHold = true; }

private async Task PlaceHoldAsync()
{
    if (string.IsNullOrWhiteSpace(_holdReason)) { _formError = "Reason required"; return; }
    _creditBusy = true;
    try
    {
        await Api.PlaceCustomerCreditHoldAsync(
            CustomerId, UserContext.TenantId.Value, _holdReason.Trim(), UserContext.UserId);
        _showHold = false;
        Notifications.Notify(NotificationSeverity.Warning, "Credit hold placed");
        await LoadAsync();
    }
    catch (Exception ex) { _formError = ex.Message; }
    finally { _creditBusy = false; }
}

private async Task ReleaseHoldAsync()
{
    _creditBusy = true;
    try
    {
        await Api.ReleaseCustomerCreditHoldAsync(
            CustomerId, UserContext.TenantId.Value, UserContext.UserId);
        Notifications.Notify(NotificationSeverity.Success, "Credit hold released");
        await LoadAsync();
    }
    catch (Exception ex) { Notifications.Notify(NotificationSeverity.Error, ex.Message); }
    finally { _creditBusy = false; }
}
```
If `ICurrentUserContext` has no `UserId`, use `UserContext.UserId` / `Subject` property available on your auth context.

## 4. Customers grid (optional)
Add column for `CreditHold` on `CustomerSummaryDto`.
