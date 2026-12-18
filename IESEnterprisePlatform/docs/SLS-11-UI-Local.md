# SLS-11 UI — local one-liners

## 1. Make ApiClient partial

In `Services/ApiClient.cs` change:

```csharp
public sealed class ApiClient
```

to:

```csharp
public sealed partial class ApiClient
```

Required so `ApiClient.SalesOrders.cs` compiles. If `EnsureSuccessAsync` / `GetAsync` are private, the partial file can call them.

If build fails on private members, either make `GetAsync` / `EnsureSuccessAsync` `private` → still OK within partial class, or copy the HTTP pattern from existing quote methods into the partial.

## 2. Nav link (MainLayout.razor)

Under Sales menu, after Quotes:

```razor
<RadzenPanelMenuItem Text="Orders" Icon="receipt_long" Path="/sales/orders" />
```

## 3. Routes

| Page | Route |
|------|--------|
| List | `/sales/orders` |
| Detail | `/sales/orders/{OrderId:guid}` |
