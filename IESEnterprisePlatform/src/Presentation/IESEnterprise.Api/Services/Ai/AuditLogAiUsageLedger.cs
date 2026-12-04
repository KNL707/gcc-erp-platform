using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.AuditLog.Application.Queries;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.Api.Services.Ai;

/// <summary>
/// P4-03: <see cref="IAiUsageLedger"/> backed by the existing AuditLog context - no new table, no migration.
/// Each successful AI call that reports token counts writes one "AiTokensUsed" audit entry; today's total is the
/// sum of those entries since 00:00 UTC. Trade-off: this adds a second audit row per AI call (next to the
/// existing AiCallSucceeded row). If that becomes noisy, fold the tokens into the existing row instead.
///
/// Cap configuration (appsettings, no migration needed):
///   "Ai": { "DailyTokenCapPerTenant": 200000, "TenantTokenCaps": { "acme": 500000, "demo": 0 } }
/// A per-tenant entry overrides the default; 0 or no value means unlimited. A per-tenant database column is a
/// possible follow-up but needs an EF migration on the platform schema.
/// </summary>
public sealed class AuditLogAiUsageLedger(
    IMediator mediator, ITenantStore tenantStore, IConfiguration config) : IAiUsageLedger
{
    public async Task<AiUsageStatus> GetStatusAsync(Guid tenantId, CancellationToken ct = default)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct);
        if (tenant is null) return new AiUsageStatus(0, null);   // unresolvable tenant: nothing to count against

        var cap = ResolveCap(tenant.Slug);
        if (cap is null or <= 0) return new AiUsageStatus(0, null);   // no cap => skip the query entirely

        var startOfDayUtc = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var used = await mediator.Send(new GetAiTokensUsedSinceQuery(tenantId, tenant.Slug, startOfDayUtc), ct);
        return new AiUsageStatus(used, cap);
    }

    public async Task RecordAsync(
        Guid tenantId, Guid businessUnitId, Guid userId, string featureKey, string provider,
        int promptTokens, int completionTokens, CancellationToken ct = default)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct);
        if (tenant is null) return;

        // Nothing to enforce and nothing to report when no cap applies: skip the write.
        var cap = ResolveCap(tenant.Slug);
        if (cap is null or <= 0) return;

        var detailsJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            featureKey, provider, promptTokens, completionTokens,
            totalTokens = (long)promptTokens + completionTokens
        });

        await mediator.Send(new RecordAuditEntryCommand(
            TenantId: tenantId, TenantSlug: tenant.Slug, BusinessUnitId: businessUnitId,
            SourceContext: "AiOrchestration", Action: "AiTokensUsed",
            ActorUserId: userId, ActorDisplayName: "AI System Call", ActorEmail: string.Empty,
            EntityType: "AiFeature", EntityId: featureKey, EntityDescription: featureKey,
            DetailsJson: detailsJson), ct);
    }

    private long? ResolveCap(string tenantSlug) =>
        config.GetValue<long?>($"Ai:TenantTokenCaps:{tenantSlug}") ?? config.GetValue<long?>("Ai:DailyTokenCapPerTenant");
}
