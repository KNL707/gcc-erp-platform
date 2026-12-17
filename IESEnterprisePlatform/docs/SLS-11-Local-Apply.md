# SLS-11 — Order list / search / permissions (backend pushed)

## Pushed

| Item | Notes |
|---|---|
| `ListSalesOrdersByBusinessUnitQuery` | Raw SQL → flat DTO |
| `GET /api/sales/orders` | tenantId + businessUnitId |
| Global search | `SalesOrder` entity type → `/sales/orders/{id}` |
| Seeder | `SalesOrder:Read/Create/Confirm/Cancel` on Sales Rep, Sales Manager, Tenant Admin, ReadOnly (Read only) |
| Detail query | `[Permission("SalesOrder:Read")]` |

## Local still

1. **Existing tenants** — seeder only runs on provision. Grant new perms via Security UI or backfill script.
2. **Web UI** — `Orders.razor` (`/sales/orders`), `OrderWorkspace.razor` (`/sales/orders/{OrderId:guid}`), ApiClient list/get methods.
3. **DataSecurity.Tests** — Pool RLS assert on `sales.SalesOrders` / lines if not already covered by SLS-10 migration.
4. Confirm **Status** column storage matches query (`ToString()` enum vs int) — if Status is stored as int, adjust SQL to CAST/CASE.

## Smoke

```http
GET /api/sales/orders?tenantId={t}&businessUnitId={bu}
GET /api/search?tenantId={t}&businessUnitId={bu}&term=SO-
```
