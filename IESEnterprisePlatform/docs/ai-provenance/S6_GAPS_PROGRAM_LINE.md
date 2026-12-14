# Gap 1 — register ProvenanceRestoreConsumeFilter

In `IESEnterprise.Api/Program.cs`, inside `x.UsingRabbitMq((ctx, cfg) => { ... })`,
immediately after:

```csharp
cfg.UseConsumeFilter(typeof(TenantContextConsumeFilter<>), ctx);
```

add:

```csharp
cfg.UseConsumeFilter(typeof(ProvenanceRestoreConsumeFilter<>), ctx);
```

## Telemetry migration (Gap 4)

```powershell
dotnet ef migrations add AddAiTelemetryCorrelationId `
  --project src/AiOrchestration/IESEnterprise.AiOrchestration `
  --startup-project src/Presentation/IESEnterprise.Api `
  --context AiOrchestrationDbContext

dotnet ef database update `
  --project src/AiOrchestration/IESEnterprise.AiOrchestration `
  --startup-project src/Presentation/IESEnterprise.Api `
  --context AiOrchestrationDbContext
```

Apply column to every tenant DB that hosts `aiorch.AiTelemetryEvents`.
