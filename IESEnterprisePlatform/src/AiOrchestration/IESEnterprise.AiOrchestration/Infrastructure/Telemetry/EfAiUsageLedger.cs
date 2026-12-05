using IESEnterprise.AiOrchestration.Infrastructure.Persistence;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.AiOrchestration.Infrastructure.Telemetry;

/// <summary>
/// P4-03: <see cref="IAiUsageLedger"/> over the P3-04 telemetry table - today's tokens are the sum of
/// TotalTokens on this tenant's AiTelemetryEvents since 00:00 UTC. No extra table, no extra audit rows.
///
/// Cap configuration (appsettings; no migration needed):
///   "Ai": { "DailyTokenCapPerTenant": 200000, "TenantTokenCaps": { "acme": 500000, "demo": 0 } }
/// A per-tenant entry overrides the default. 0, missing, or unparseable means unlimited.
/// A per-tenant database column would be a possible follow-up but needs an EF migration.
/// </summary>
public sealed class EfAiUsageLedger(
    IAiOrchestrationDbContextResolver dbResolver,
    ITenantStore tenantStore,
    IConfiguration config) : IAiUsageLedger
{
    public async Task<AiUsageStatus> GetStatusAsync(Guid tenantId, CancellationToken ct = default)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct);
        if (tenant is null) return new AiUsageStatus(0, null);        // unresolvable tenant: nothing to count against

        var cap = ResolveCap(tenant.Slug);
        if (cap is null or <= 0) return new AiUsageStatus(0, null);   // no cap => skip the query entirely

        var startOfDayUtc = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        await using var db = await dbResolver.CreateFor(tenant.Slug, ct);
        var used = await db.AiTelemetryEvents
            .Where(e => e.TenantId == tenantId && e.OccurredAtUtc >= startOfDayUtc)
            .SumAsync(e => (long?)e.TotalTokens, ct) ?? 0L;

        return new AiUsageStatus(used, cap);
    }

    internal long? ResolveCap(string tenantSlug) =>
        Parse(config[$"Ai:TenantTokenCaps:{tenantSlug}"]) ?? Parse(config["Ai:DailyTokenCapPerTenant"]);

    private static long? Parse(string? raw) => long.TryParse(raw, out var v) ? v : null;
}
