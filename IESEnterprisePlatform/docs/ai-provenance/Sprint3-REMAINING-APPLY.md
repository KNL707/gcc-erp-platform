# Sprint 3 remaining apply (after 2f045ca review)

## Status confirmed

| Item | Status |
|------|--------|
| S3-2 Opportunity columns + ApplyProvenance | **Missing** (commit message claimed it; only Lead was done) |
| S3-3 Migration | Lead-only; nvarchar(max) vs config 32; no filtered index |
| S3-4 Handlers + Touch | **Missing** |
| S3-5 GET /api/auditlog/my-ai-activity | **Missing** |
| S3-6 Page | Present; needs DTO + ApiClient fix (this pack) |
| S3-7 Badge | **Missing** |

## 1. Opportunity (S3-2)

In `Opportunity.cs` add (mirror Lead):

```csharp
public string? ChangeOrigin { get; private set; }
public Guid? AiCorrelationId { get; private set; }

public void ApplyProvenance(IESEnterprise.Platform.SharedKernel.Provenance.WriteProvenance? provenance)
{
    if (provenance is null) return;
    if (provenance.Origin == IESEnterprise.Platform.SharedKernel.Provenance.ChangeOrigin.User)
        return;
    ChangeOrigin = provenance.Origin;
    if (provenance.CorrelationId is Guid cid)
        AiCorrelationId = cid;
}
```

In `OpportunityConfiguration`:

```csharp
builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
builder.Property(x => x.AiCorrelationId);
builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
    .HasDatabaseName("IX_Opportunities_Tenant_AiCorrelation")
    .HasFilter("[AiCorrelationId] IS NOT NULL");
```

## 2. Migration (S3-3) — regenerate, do not hand-edit forever

After Opportunity properties exist:

```powershell
dotnet ef migrations remove --project src/Engagement/IESEnterprise.CustomerRelationship --startup-project src/Presentation/IESEnterprise.Api --context CrmDbContext
# only if not applied yet; if applied, add a new fix-up migration instead

dotnet ef migrations add FixLeadOpportunityProvenance --project src/Engagement/IESEnterprise.CustomerRelationship --startup-project src/Presentation/IESEnterprise.Api --context CrmDbContext
```

`Up()` must include:

- Alter `crm.Leads.ChangeOrigin` → `nvarchar(32)`
- Create filtered `IX_Leads_Tenant_AiCorrelation`
- Add `ChangeOrigin nvarchar(32)` + `AiCorrelationId` on `crm.Opportunities`
- Create filtered `IX_Opportunities_Tenant_AiCorrelation`

## 3. Handlers (S3-4)

Inject `IWriteProvenanceAccessor provenance` into:

- `CreateLeadHandler`
- `SetLeadQualificationDetailsHandler`
- `ConvertLeadHandler`

After successful domain mutate, before/after repository save:

```csharp
lead.ApplyProvenance(provenance.Current);
provenance.Touch("Lead", lead.Id.Value, "Created"); // or Updated / Converted
```

On convert also:

```csharp
opportunity.ApplyProvenance(provenance.Current);
provenance.Touch("Opportunity", opportunity.Id.Value, "Created");
// if CreateAccount / CreateContact:
provenance.Touch("Account", account.Id.Value, "Created");
provenance.Touch("Contact", contact.Id.Value, "Created");
```

CRM project needs ProjectReference to SharedKernel if not already present.

## 4. API (S3-5)

- Implement `ListMyAiActivityHandler` against AuditEntry (filter by tenant + current user id from token, not query).
- Map:

```csharp
app.MapGet("/api/auditlog/my-ai-activity", async (int? take, ISender sender, CancellationToken ct) =>
{
    var items = await sender.Send(new ListMyAiActivityQuery(take ?? 50), ct);
    return Results.Ok(items);
}).RequireAuthorization();
```

Tenant from resolution middleware; **no** `userId` query param.

## 5. ApiClient (S3-6 compile fix)

```csharp
public Task<IReadOnlyList<AiActivityItemDto>?> ListMyAiActivityAsync(
    Guid tenantId, string tenantSlug, int take = 50, CancellationToken ct = default)
    => GetAsync<IReadOnlyList<AiActivityItemDto>>(
        $"/api/auditlog/my-ai-activity?tenantId={tenantId}&take={take}", ct);
```

(`GetAsync` already stamps tenant via `AddTenantHeader`.)

DTO: `Services/AiActivityItemDto.cs` (this pack).

## 6. Nav link

Next to AI Workflows in MainLayout / nav:

```html
<RadzenPanelMenuItem Text="My AI Activity" Path="ai/activity" Icon="history" />
```

## 7. Badge (S3-7)

Expose `ChangeOrigin` / `AiCorrelationId` on Lead and Opportunity detail DTOs + map in queries. On detail pages:

```razor
@if (Model.ChangeOrigin == "AiAgent")
{
    <RadzenBadge Text="AI" BadgeStyle="BadgeStyle.Info" />
}
```

## Origin length decision

Use **nvarchar(32)** everywhere (config + migration + snapshot).
