# S3-6 / S3-7 local apply

## S3-6 ApiClient (compile fix)

In `ApiClient.cs`, ensure:

```csharp
public Task<IReadOnlyList<AiActivityItemDto>?> ListMyAiActivityAsync(
    Guid tenantId, string tenantSlug, int take = 50, CancellationToken ct = default)
    => GetAsync<IReadOnlyList<AiActivityItemDto>>(
        $"/api/auditlog/my-ai-activity?take={take}", ct);
```

- One-arg `GetAsync` only (tenant header is stamped by `AddTenantHeader`).
- Optional `tenantId` in query is unused by the API (token is source of truth); keep or drop.
- `AiActivityItemDto` lives in `Services/AiActivityItemDto.cs` (already on branch).
- Property names match `MyAiActivityItem` from the API for JSON case-insensitive deserialize.

## S3-6 Nav

In `MainLayout.razor` (next to AI Workflows):

```html
<RadzenPanelMenuItem Text="My AI Activity" Path="ai/activity" Icon="history" />
```

Verify:

```powershell
Select-String -Path "src\Presentation\IESEnterprise.Web\Components\Layout\MainLayout.razor" -Pattern "ai/activity|My AI Activity"
```

## S3-7 Badge

1. Add to Lead / Opportunity **detail DTOs** (query projections):

```csharp
string? ChangeOrigin,
Guid? AiCorrelationId
```

2. Map from aggregate in the GetLead / GetOpportunity handlers.

3. On detail pages (LeadDetail / OpportunityDetail):

```razor
@if (Model?.ChangeOrigin == "AiAgent")
{
    <RadzenBadge Text="AI" BadgeStyle="BadgeStyle.Info" title="Created or last written by AI" />
}
else if (Model?.ChangeOrigin == "System")
{
    <RadzenBadge Text="System" BadgeStyle="BadgeStyle.Secondary" />
}
```

Exact DTO/page names vary — search:

```powershell
Select-String -Path "src\Engagement\**\*Query*.cs","src\Presentation\IESEnterprise.Web\Components\Pages\CRM\*.razor" -Pattern "LeadDetailDto|OpportunityDetailDto|GetLead"
```
