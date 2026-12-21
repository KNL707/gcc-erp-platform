# SLS-23 — How to link contract → confirm (consume) / cancel (release)

## Flow
1. **Contract** must be **Active** (`/sales/contracts/{id}` → Activate).
2. Open **Draft** sales order (`/sales/orders/{id}`).
3. **Sales contract (call-off)** card → pick Active contract → **Link**.
4. **Confirm** → `ContractCallOffEntry` Consume (when GrandTotal > 0).
5. **Cancel** (after confirm) → Release restores remaining.

## Already on API
- `PUT /api/sales/orders/{id}/assign-contract`
- `AssignSalesContractCommand`
- Confirm/Cancel handlers call `ContractCallOffService`

## UI files
- `ApiClient.AssignSalesContractAsync` (pushed)
- `OrderWorkspace.razor` full file: `artifacts/sls-23-calloff/Web/OrderWorkspace.ContractLink.razor`
  (copy over `Components/Pages/Sales/OrderWorkspace.razor` if not merged)

## Note on zero totals
Orders with `GrandTotal == 0` skip consume (avoids "amount must be positive"). Use a non-zero line for real call-off tests.
