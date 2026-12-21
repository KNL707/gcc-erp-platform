# SLS-25 — Call lists & atomic lease

**Branch:** `feature/sls-15b-customer-master`  
**Date:** 2026-12-21

## Delivered on remote

- `Domain/Aggregates/CallList.cs` + `CallListParticipant` lease methods
- `Domain/ValueObjects/CallListValueObjects.cs`
- `Infrastructure/Persistence/Configurations/CallListConfiguration.cs` (RowVersion + explicit converters)
- `Domain/Ports/Repositories/ICallListRepository.cs`
- `Infrastructure/Persistence/Repositories/SqlServerCallListRepository.cs` — atomic `UPDATE TOP (1) … OUTPUT`
- `Application/Commands/CallListCommands.cs`
- Tests: place `CallListLeaseTests.cs` under SalesManagement test project

## Local wire-up (required)

### SalesDbContext

```csharp
public DbSet<CallList> CallLists => Set<CallList>();
// OnModelCreating:
modelBuilder.ApplyConfiguration(new CallListConfiguration());
```

### DI

```csharp
services.AddScoped<ICallListRepository, SqlServerCallListRepository>();
```

### Migration

```powershell
dotnet ef migrations add AddCallLists `
  --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
```

Apply Model/Pool/IesStrategy. Open `Up()` — must create `CallLists` + `CallListParticipants` with `RowVersion`.

### Permissions seed

`CallList:Create`, `CallList:Manage`, `CallList:Claim`, `CallList:Read`

## DoD

- [ ] DbContext + DI wired
- [ ] Migration non-empty + applied
- [ ] `CallListLeaseTests` green
- [ ] Parallel claim-next → exactly one winner
