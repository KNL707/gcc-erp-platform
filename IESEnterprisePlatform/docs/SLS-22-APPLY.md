# SLS-22 — SalesContract spine

**Depends:** 15B-2

## On branch
- `SalesContract` + owned lines
- EF `SalesContractConfiguration`
- Full pack: `artifacts/sls-22-contract/` (commands, queries, allocator, tests)

## Local required
1. `DocumentType.SalesContract = 5` in `EnterpriseStructureEnums.cs`
2. SalesDbContext DbSet + ApplyConfiguration
3. Register `ContractNumberAllocator`
4. Migration `AddSalesContracts`
5. Endpoints create / activate / list / get

## Exit
Activate contract for a Customer.

## Next
SLS-23 call-off ledger.
