# CM-2 — CRM Account profile — local apply

**Branch:** `feature/sls-15b-customer-master`

## Pull

- `Domain/ValueObjects/AccountProfileEnums.cs`
- `Domain/Entities/AccountIdentifier.cs`
- `Domain/Aggregates/Account.cs` (replace with CM-2 body)
- Append `AccountOwnerChanged` to `CrmEvents.cs`
- `Infrastructure/.../AccountProfileConfiguration.cs`
- `Application/Commands/AccountProfileCommands.cs`

## DbContext

```csharp
public DbSet<AccountIdentifier> AccountIdentifiers => Set<AccountIdentifier>();
modelBuilder.ApplyConfiguration(new AccountProfileConfiguration());
modelBuilder.ApplyConfiguration(new AccountIdentifierConfiguration());
```

## Migration

```powershell
dotnet ef migrations add AddAccountProfileCm2 --context CrmDbContext `
  --project src/Engagement/IESEnterprise.CustomerRelationship `
  --startup-project src/Presentation/IESEnterprise.Api
# if empty Up: additive nullable columns on Accounts + AccountIdentifiers table
dotnet ef database update --context CrmDbContext `
  --project src/Engagement/IESEnterprise.CustomerRelationship `
  --startup-project src/Presentation/IESEnterprise.Api
```

Apply Model / Pool / IesStrategy. RLS join-based on AccountIdentifiers.

## Next: CM-4 Customer core expansion (or CM-3 hierarchy polish if needed)
