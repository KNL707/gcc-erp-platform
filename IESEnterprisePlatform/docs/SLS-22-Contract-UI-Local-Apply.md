# SLS-22 — Contract create UI + API surface

## Why “no option”

Domain + commands already existed. The Contracts page was a stub with no New Contract button and no HTTP endpoints.

## Local wire-up

```csharp
// Program.cs after MapSalesOrderEndpoints()
app.MapSalesContractEndpoints();
```

1. Apply migration `AddSalesContracts` if needed.
2. Create a Customer first (Sales → Customers).
3. Sales → Contracts → **New Contract**.
