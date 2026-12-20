# SLS-23 — Call-off ledger & guards

**Depends:** 22

## Delivered
- `ContractCallOffEntry` (Consume/Release)
- `ContractCallOffService` (balance, over-draw, date window)
- Confirm/Cancel wire snippets in artifacts
- Expiry alerts query + Contracts UI shells in `artifacts/sls-23-calloff/`

## Local
1. `SalesOrder.SalesContractId` (nullable) + migration column
2. DbSet `ContractCallOffEntries` + config
3. DI `ContractCallOffService`; inject into Confirm/Cancel
4. Migration `AddContractCallOffLedger`

## Exit
Over-draw rejected; cancel restores remaining.
