# Confirm handler — skip call-off when GrandTotal is 0

In `ConfirmSalesOrderCommandHandler`, change:

```csharp
if (order.SalesContractId is { } contractId && contractId != Guid.Empty)
```

to:

```csharp
if (order.SalesContractId is { } contractId && contractId != Guid.Empty
    && order.GrandTotal > 0m)
```

Your test order SO-9eae915d has **Grand total AED 0.00** — without this skip, Confirm throws "Call-off amount must be positive".
Use a line with unit price > 0 for a real consume test.
