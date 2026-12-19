# SLS-15A (Wave 0) Closeout — Sales outbox path

**Date:** 2026-12-19  
**Branch:** `feature/sls-15b-customer-master`  
**Status:** Durable Sales outbox implemented (Campaign/CRM shape). Local full build / arch / DataSecurity still required on workstation.

## Publish path (canonical)

**Sales publishes domain events via `SalesOutboxDispatcher.Stage` → `sales.SalesOutboxMessages` (same transaction as aggregate) → `SalesOutboxPublisher` (hosted service) → `IBus.Publish`.**

Not used: MassTransit EF `OutboxState` on SalesDbContext (tenant-resolved connection; same failure mode as marketing).

Not used after this change: post-commit `IOutboxDispatcher` / `MassTransitOutboxDispatcher` on `SqlServerSalesOrderRepository`.

## Files added

| Path | Role |
|------|------|
| `Domain/Entities/SalesOutboxMessage.cs` | Durable outbox entity |
| `Infrastructure/Persistence/Configurations/SalesOutboxMessageConfiguration.cs` | EF mapping |
| `Infrastructure/Persistence/Repositories/SalesOutboxDispatcher.cs` | Stage whitelist before SaveChanges |
| `Infrastructure/Messaging/SalesOutboxPublisher.cs` | Tenant poll + publish worker |
| `Infrastructure/Persistence/Migrations/20261219170500_AddSalesOutboxMessages.cs` | Table + indexes |

## Files updated

| Path | Change |
|------|--------|
| `SalesDbContext.cs` | `DbSet<SalesOutboxMessage>` + ApplyConfiguration |
| `SqlServerSalesOrderRepositories.cs` | Stage before SaveChanges; drop `IOutboxDispatcher` |
| `SqlServerSalesRepositories.cs` (`SqlServerQuoteRepository`) | Stage before SaveChanges on Add/Update |
| `SalesManagementExtensions.cs` | Register dispatcher + hosted publisher |

## Whitelist (initial)

- `SalesOrderConfirmed`
- `SalesOrderCancelled`

Expand in SLS-15B-2+ for Customer promotion / merge events.

## Hub inventory (Wave 0)

| Hub | Path |
|-----|------|
| Quote | `Domain/Aggregates/Quote.cs` |
| SalesOrder | `Domain/Aggregates/SalesOrder.cs`, `SalesOrder.Standalone.cs` |
| Creator | `SalesOrderFromAcceptedQuoteCreator` in `Application/Commands/SalesOrderCommands.cs` |
| CreateSalesOrderCommand | `Application/Commands/CreateSalesOrderCommand.cs` |
| Order repo | `SqlServerSalesOrderRepositories.cs` |
| Quote repo | `SqlServerSalesRepositories.cs` |

## Still required on local machine

1. `dotnet build` solution including Web; architecture 11/11; DataSecurity.Tests.  
2. Apply migration to Model / Pool / IesStrategy.  
3. Optionally regenerate EF snapshot/Designer for `AddSalesOutboxMessages` if tooling complains.  
4. Confirm `IIdempotentCommand` / `IdempotencyBehaviour` types in SharedKernel before agent write handlers.  
5. RLS notes for `activitylog` / `aiorch` (deferred detail).  
6. `graphify update .` after inventory.

## Exit for 15B-1

Outbox path is **real in source**. Do not start Customer aggregate until local build + migration apply are green.
