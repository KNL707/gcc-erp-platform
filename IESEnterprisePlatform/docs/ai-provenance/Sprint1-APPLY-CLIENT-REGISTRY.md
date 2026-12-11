# Sprint 1 — Apply McpApiClient + AiToolRegistry (local)

**Status**

| File | Remote status |
|---|---|
| `AiAssistOrchestrator.cs` | **Updated on branch** (mint `WriteProvenance.ForChat` after confirm) |
| `McpApiClient.cs` | **Needs local restore** — a partial push truncated the file. Do **not** build against remote tip until restored. |
| `AiToolRegistry.cs` | **Needs local apply** of InvokeAsync provenance overload |

## Restore + apply (from your machine)

```powershell
cd "D:\Intelligent Design\IESEnterprisePlatform"
git fetch origin
git checkout feature/ai-provenance-sprint1

# 1) Restore full McpApiClient from pre-truncation commit on this branch history,
#    or from your local backup / artifacts copy:
# Option A — last good commit before bad McpApiClient push (adjust SHA if needed):
git log --oneline -- src/Presentation/IESEnterprise.McpServer/Services/McpApiClient.cs | Select-Object -First 10
# Then e.g.:
# git checkout <good-sha> -- src/Presentation/IESEnterprise.McpServer/Services/McpApiClient.cs

# Option B — use the APPLIED full file from the agent artifacts folder if you synced it:
# copy ...\artifacts\Sprint1\McpApiClient.APPLIED.cs to
#   src\Presentation\IESEnterprise.McpServer\Services\McpApiClient.cs
```

### McpApiClient changes required (if restoring from pre-Sprint1)

1. `using IESEnterprise.Platform.SharedKernel.Provenance;`
2. Property: `public WriteProvenance? CurrentProvenance { get; set; }`
3. Change `AddAuthAndTenantHeaders` to **instance** method and when `CurrentProvenance` is set, add:
   - `X-Change-Origin`, `X-Ai-Correlation-Id`, `X-Ai-Path`, `X-Ai-Feature`
   - `X-Ai-Requested-By`, `X-Ai-Approved-By`, `X-Ai-Parent-Correlation-Id`

### AiToolRegistry changes required

1. `using IESEnterprise.Platform.SharedKernel.Provenance;`
2. Overload `InvokeAsync(name, args, WriteProvenance? provenance, ct)`
3. In core: `_api.CurrentProvenance = provenance; try { await t.Invoke... } finally { _api.CurrentProvenance = null; }`

Full patched copies (when available in project artifacts):

- `artifacts/Sprint1/McpApiClient.APPLIED.cs`
- `artifacts/Sprint1/AiToolRegistry.APPLIED.cs`
- `artifacts/Sprint1/AiAssistOrchestrator.APPLIED.cs` (already on remote)

## Verify

```powershell
Select-String -Path "src\Presentation\IESEnterprise.McpServer\Services\McpApiClient*.cs" -Pattern "X-Ai-|CurrentProvenance|WriteProvenance"
Select-String -Path "src\Presentation\IESEnterprise.Web\Services\AI\AiToolRegistry*.cs" -Pattern "WriteProvenance|CurrentProvenance"
Select-String -Path "src\Presentation\IESEnterprise.Web\Services\AI\AiAssistOrchestrator.cs" -Pattern "WriteProvenance|ForChat"
```

All three should return hits. Then commit and push.
