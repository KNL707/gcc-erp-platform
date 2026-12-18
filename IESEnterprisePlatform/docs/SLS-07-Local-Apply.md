# SLS-07 Local Apply — SalesOrder API + commission consumers

## Pushed

| Item | Path |
|---|---|
| Endpoints | `Api/Endpoints/SalesOrderEndpoints.cs` |
| Query | `Application/Queries/SalesOrderQueries.cs` |
| Consumers | `Infrastructure/Messaging/SalesOrderCommissionConsumers.cs` |
| Events | `SalesOrderDomainEvents.cs` (+ `ITenantScopedMessage`) |

## 1. Map endpoints (Program or SalesEndpoints)

```csharp
app.MapSalesOrderEndpoints();
```

Same style as `MapSalesQuoteLifecycleEndpoints`.

## 2. Register MassTransit consumers

In `SalesManagementExtensions.AddSalesManagementConsumers`:

```csharp
configurator.AddConsumer<SalesOrderConfirmedConsumer>();
configurator.AddConsumer<SalesOrderCancelledConsumer>();
```

## 3. Domain events → bus

Confirm/Cancel raise domain events on the aggregate. They only reach MassTransit if your existing **outbox / domain-event dispatcher** publishes `IDomainEvent` after `SaveChanges` (ADR-004). If SalesOrder events are not dispatched yet, wire the same path used for CRM opportunity events.

## 4. API surface

| Method | Path | Body |
|---|---|---|
| POST | `/api/sales/orders/from-quote` | tenantId, businessUnitId, quoteId, orderNumber, buyerTaxRegistrationNumber? |
| PUT | `/api/sales/orders/{id}/confirm` | tenantId, businessUnitId |
| PUT | `/api/sales/orders/{id}/cancel` | tenantId, businessUnitId, reason |
| GET | `/api/sales/orders/{id}?tenantId=` | — |

## 5. Commission behaviour

- **Confirmed:** active `CommissionPlan` for BU → `CommissionRecord` at tier for 100% attainment (or highest tier). No plan / no rep → log skip.
- **Cancelled:** for each record with net > 0, `AppendClawback(net, reason)`.
- Idempotent: existing records for order → skip create.

## 6. Still later

- Document numbering for `OrderNumber`
- RLS on order/commission tables
- Quota/attainment-based tier selection (not fixed 100%)
