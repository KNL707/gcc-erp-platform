# P2-11 — Email suppression wiring

## Already added

- `EmailSuppression` entity
- `IEmailSuppressionRepository` + SQL implementation
- EF configuration (`marketing.EmailSuppressions`)
- Unsubscribe endpoint design (extend `EmailTrackingEndpoints`)

## Required follow-ups (apply locally — large files)

### 1. MarketingDbContext

```csharp
public DbSet<EmailSuppression> EmailSuppressions => Set<EmailSuppression>();
```

Ensure `EmailSuppressionConfiguration` is applied in `OnModelCreating`.

### 2. DI (`CampaignManagementExtensions`)

```csharp
services.AddScoped<IEmailSuppressionRepository, SqlServerEmailSuppressionRepository>();
```

### 3. CampaignSendWorker.ProcessEmailAttemptsAsync

Before `emailDispatcher.SendDirectAsync`:

```csharp
var suppressed = await db.Set<EmailSuppression>().AsNoTracking()
    .AnyAsync(s => s.TenantId == tenantId
                && s.EmailNormalized == EmailSuppression.Normalize(member.Email!), ct);
if (suppressed)
{
    attempt.MarkFailed("Suppressed: recipient unsubscribed or blocked.");
    await db.SaveChangesAsync(ct);
    continue;
}
```

(Prefer injecting `IEmailSuppressionRepository` once the worker DI can resolve marketing-scoped repos.)

### 4. Unsubscribe endpoint

Add to `EmailTrackingEndpoints.MapEmailTrackingEndpoints`:

```csharp
app.MapGet("/track/unsubscribe/{tenantSlug}", HandleUnsubscribeAsync)
    .WithName("EmailUnsubscribe")
    .ExcludeFromDescription();
```

Handler: resolve tenant, `EmailSuppression.Create(tenantId, email, "Unsubscribed", "link")`, upsert, return simple HTML confirmation.

### 5. Migration

```bash
dotnet ef migrations add AddEmailSuppressions \
  --project src/Engagement/IESEnterprise.CampaignManagement \
  --startup-project src/Presentation/IESEnterprise.Api \
  --context MarketingDbContext
```

### 6. Optional List-Unsubscribe header

When building outbound mail, add:
`List-Unsubscribe: <https://{public}/track/unsubscribe/{slug}?email={urlencoded}>`
