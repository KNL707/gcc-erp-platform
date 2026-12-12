# S3-6 / S3-7 finish (local apply)

ApiClient `ListMyAiActivityAsync` already uses one-arg `GetAsync` — **S3-6 client is OK**.

## 1. Nav (MainLayout.razor)

Inside `@if (IsAdmin)` next to AI Workflows:

```html
<RadzenPanelMenuItem Text="My AI Activity" Icon="history" Path="/ai/activity" />
```

## 2. LeadDetailResponse + OpportunityResponse (CrmQueries.cs)

Add trailing optional fields:

```csharp
string? ChangeOrigin = null,
Guid? AiCorrelationId = null
```

Map:

```csharp
// LeadDetailResponse construction
lead.ChangeOrigin,
lead.AiCorrelationId

// OpportunityResponse MapToResponse
opp.ChangeOrigin,
opp.AiCorrelationId
```

## 3. OpportunityDetailDto (bottom of ApiClient.cs)

```csharp
public sealed record OpportunityDetailDto(
    ...
    Guid? AssignedToUserId = null,
    string? AssignedToUserName = null,
    string? ChangeOrigin = null,
    Guid? AiCorrelationId = null);
```

## 4. Badge UI

**LeadQualify.razor** — in `lq-sub` next to status:

```razor
@if (_lead.ChangeOrigin == "AiAgent")
{
    <RadzenBadge Text="AI" BadgeStyle="BadgeStyle.Info" title="Written by AI" />
}
else if (_lead.ChangeOrigin == "System")
{
    <RadzenBadge Text="System" BadgeStyle="BadgeStyle.Secondary" />
}
```

**OpportunityDetail.razor** — in `od-badge-row`:

```razor
@if (_opp.ChangeOrigin == "AiAgent")
{
    <RadzenBadge Text="AI" BadgeStyle="BadgeStyle.Info" title="Written by AI" />
}
else if (_opp.ChangeOrigin == "System")
{
    <RadzenBadge Text="System" BadgeStyle="BadgeStyle.Secondary" />
}
```

## Verify

```powershell
Select-String -Path "src\Presentation\IESEnterprise.Web\Components\Layout\MainLayout.razor" -Pattern "ai/activity"
Select-String -Path "src\Engagement\IESEnterprise.CustomerRelationship\Application\Queries\CrmQueries.cs" -Pattern "ChangeOrigin"
Select-String -Path "src\Presentation\IESEnterprise.Web\Services\ApiClient.cs" -Pattern "ChangeOrigin"
Select-String -Path "src\Presentation\IESEnterprise.Web\Components\Pages\CRM\LeadQualify.razor","src\Presentation\IESEnterprise.Web\Components\Pages\CRM\OpportunityDetail.razor" -Pattern "ChangeOrigin|RadzenBadge"
dotnet build
```
