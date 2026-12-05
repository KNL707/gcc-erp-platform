using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Infrastructure.Persistence;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.AiOrchestration.Infrastructure.Telemetry;

/// <summary>
/// P3-04: writes AiTelemetryCallRecord rows into the tenant aiorch schema.
/// Failures are logged and swallowed so telemetry never faults the AI call path.
///
/// P4 fix: this used to inject AiOrchestrationDbContext directly, but that context is never registered in DI
/// (it is built per tenant by <see cref="IAiOrchestrationDbContextResolver"/>), so resolving the sink would have
/// thrown. It now resolves the tenant's slug and builds a tenant-scoped context per write, like every other
/// aiorch write path.
/// </summary>
public sealed class EfAiTelemetrySink(
    IAiOrchestrationDbContextResolver dbResolver,
    ITenantStore tenantStore,
    ILogger<EfAiTelemetrySink> logger) : IAiTelemetrySink
{
    public async Task RecordCallAsync(AiTelemetryCallRecord record, CancellationToken ct = default)
    {
        try
        {
            var tenant = await tenantStore.FindByIdAsync(new TenantId(record.TenantId), ct);
            if (tenant is null)
            {
                logger.LogWarning("P3-04 telemetry: tenant {Tenant} not found; dropping record for {FeatureKey}",
                    record.TenantId, record.FeatureKey);
                return;
            }

            await using var db = await dbResolver.CreateFor(tenant.Slug, ct);
            var entity = AiTelemetryEvent.Create(
                record.TenantId,
                record.BusinessUnitId,
                record.UserId,
                record.FeatureKey,
                record.Provider,
                record.Model,
                record.PromptTokens,
                record.CompletionTokens,
                record.TotalTokens,
                record.LatencyMs,
                record.Succeeded,
                record.Error,
                record.OccurredAtUtc,
                id: record.TelemetryId);

            db.AiTelemetryEvents.Add(entity);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "P3-04 telemetry write failed for feature {FeatureKey}", record.FeatureKey);
        }
    }

    public async Task RecordFeedbackAsync(
        Guid telemetryId,
        Guid tenantId,
        AiUserFeedback feedback,
        string? notes = null,
        CancellationToken ct = default)
    {
        try
        {
            var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct);
            if (tenant is null)
            {
                logger.LogWarning("P3-04 feedback: tenant {Tenant} not found", tenantId);
                return;
            }

            await using var db = await dbResolver.CreateFor(tenant.Slug, ct);
            var entity = await db.AiTelemetryEvents
                .FirstOrDefaultAsync(x => x.Id == telemetryId && x.TenantId == tenantId, ct);
            if (entity is null)
            {
                logger.LogWarning("P3-04 feedback: telemetry {Id} not found for tenant {Tenant}", telemetryId, tenantId);
                return;
            }

            entity.ApplyFeedback((int)feedback, notes);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "P3-04 feedback write failed for {Id}", telemetryId);
        }
    }
}
