# CM-8 + CM-9 APPLY

## CM-8 DbSet (done on branch)
`CrmDbContext` registers `CommunicationConsents` + `CommunicationConsentConfiguration`.

## CM-9 (done on branch)
- `CustomFieldDefinition` / `CustomFieldValue`
- EF configs, commands, queries
- EntityType: Account, Contact, Lead, Opportunity

## Local migration
```powershell
dotnet ef migrations add AddConsentAndCustomFields `
  --context CrmDbContext `
  --project src/Engagement/IESEnterprise.CustomerRelationship `
  --startup-project src/Presentation/IESEnterprise.Api

dotnet ef database update `
  --context CrmDbContext `
  --project src/Engagement/IESEnterprise.CustomerRelationship `
  --startup-project src/Presentation/IESEnterprise.Api
```
Apply Model / Pool / IesStrategy.

Fallback hand-written Up(): `artifacts/cm-9-customfields/Crm/20261222170000_AddConsentAndCustomFields.cs`

## DI
```csharp
services.AddScoped<ConsentEmailSuppressionBridge>();
```
Permissions: `Consent:Read|Manage`, `CustomField:Read|Manage`.
