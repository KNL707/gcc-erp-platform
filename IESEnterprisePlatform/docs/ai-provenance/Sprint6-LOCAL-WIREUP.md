# Sprint 6 — local wire-up after pull

Most S6 code is on `feature/ai-provenance-sprint1`. Complete these three local edits:

## 1. Program.cs — register the report

After:

```csharp
builder.Services.AddReport<OpsAuditActivityDefinition, OpsAuditActivityHandler>();
```

add:

```csharp
builder.Services.AddReport<OpsAiAgentActivityDefinition, OpsAiAgentActivityHandler>();
```

(`using IESEnterprise.Reporting.Ops;` should already exist.)

## 2. ApiClient.cs — explorer client method

Next to `ListMyAiActivityAsync`:

```csharp
public Task<IReadOnlyList<AiAuditExplorerItemDto>?> ListAiAuditExplorerAsync(
    string? changeOrigin = null,
    string? feature = null,
    string? path = null,
    string? entityType = null,
    int take = 100,
    CancellationToken ct = default)
{
    var parts = new List<string> { $"take={take}" };
    if (!string.IsNullOrWhiteSpace(changeOrigin))
        parts.Add($"changeOrigin={Uri.EscapeDataString(changeOrigin)}");
    if (!string.IsNullOrWhiteSpace(feature))
        parts.Add($"feature={Uri.EscapeDataString(feature)}");
    if (!string.IsNullOrWhiteSpace(path))
        parts.Add($"path={Uri.EscapeDataString(path)}");
    if (!string.IsNullOrWhiteSpace(entityType))
        parts.Add($"entityType={Uri.EscapeDataString(entityType)}");
    return GetAsync<IReadOnlyList<AiAuditExplorerItemDto>>(
        $"/api/auditlog/ai-explorer?{string.Join("&", parts)}", ct);
}
```

## 3. MainLayout.razor — nav link

Inside the admin AI menu block, after My AI Activity:

```razor
<RadzenPanelMenuItem Text="AI Audit Explorer" Icon="policy" Path="/ai/audit-explorer" />
```

## Verify

```powershell
git pull
dotnet build
dotnet test tests/IESEnterprise.Platform.Tests --filter "FullyQualifiedName~AgentReportPolicyTests"
```

Open `/ai/audit-explorer` when signed in as Admin / Report:Ops.AuditActivity.
