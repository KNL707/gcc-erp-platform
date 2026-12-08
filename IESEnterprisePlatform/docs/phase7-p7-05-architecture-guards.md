# P7-05 — Autonomy architecture guards

| Guard | Where |
|-------|--------|
| `AutonomyEnabled` defaults false in settings record | `AutonomyDefaultsArchitectureTests` |
| Allow-list ∩ write tools = ∅ | same |
| Allow-list shape `recompute.*` / `enrich.*` only | same |
| Migration `defaultValue: false` for AutonomyEnabled | scans `20261208180000_AddTenantAutonomyConfig.cs` |

Apply migration on Platform DB:

```powershell
dotnet ef database update --project src/Platform/IESEnterprise.Platform.Provisioning --startup-project src/Presentation/IESEnterprise.Api
```

(or your usual Aspire migrate path)

Then:

```powershell
dotnet test tests/IESEnterprise.Architecture.Tests --filter FullyQualifiedName~AutonomyDefaults
```
