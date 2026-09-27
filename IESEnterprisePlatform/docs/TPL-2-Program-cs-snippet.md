# TPL-2 — one-line change required in Program.cs

After `builder.Services.AddMemoryCache();` (or next to other service registrations), add:

```csharp
using IESEnterprise.Api.Infrastructure;

// ...
builder.Services.AddMemoryCache();
builder.Services.AddWhatsAppDistributedCache(builder.Configuration); // TPL-2 ADR-012 Redis
```

This wires `IDistributedCache` to Aspire Redis (`ConnectionStrings:redis`) or falls back to in-memory distributed cache when Redis is not configured.

## Permission for existing tenants

New permission string: `Campaigns:ViewTemplates`

Add it to roles that should view WhatsApp templates (Marketing Specialist, Marketing / Campaign Manager, Tenant / Platform Admin, ReadOnlyAnalyst as appropriate). `SystemRoleSeeder` must be updated for **new** tenants; existing tenants need a data migration or admin UI grant.

Suggested seeder additions:
- Marketing Specialist / Creator: `Campaigns:ViewTemplates`
- Marketing / Campaign Manager: `Campaigns:ViewTemplates`
- Tenant / Platform Admin: `Campaigns:ViewTemplates`
- ReadOnlyAnalyst: `Campaigns:ViewTemplates`
