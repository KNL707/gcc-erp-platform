using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.Api.Services.Ai; // composition-root-level adapter — see note below on placement

/// <summary>
/// F2's real implementation of IAiCallAuditSink (F1's port). Adapts AI
/// provider call outcomes into RecordAuditEntryCommand.
/// ⚠️ KNOWN DEGRADATION: AiFeatureContext carries only UserId (Guid), no
/// display name/email — RecordAuditEntryCommand requires both. Using
/// placeholder strings rather than fabricating a user-directory lookup
/// that was never confirmed to exist. Audit entries from AI calls will show
/// "AI System Call" / empty email until AiFeatureContext gains real fields
/// or a lookup is wired — readability gap only, not a correctness/security
/// one, so treating this as acceptable to ship rather than blocking on it.
/// </summary>
public sealed class AiCallAuditSink(IMediator mediator, ITenantStore tenantStore) : IAiCallAuditSink
{
    public async Task RecordAsync(
        string featureKey, AiFeatureContext ctx, bool succeeded,
        string modelUsed, TimeSpan latency, string? error, CancellationToken ct = default)
    {
        var tenantId = new TenantId(ctx.TenantId);
        var tenant = await tenantStore.FindByIdAsync(tenantId, ct);
        if (tenant is null) return; // can't audit without a resolvable tenant — degrade silently, never fault the AI call itself

        var detailsJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            featureKey,
            succeeded,
            modelUsed,
            latencyMs = latency.TotalMilliseconds,
            error
        });

        await mediator.Send(new RecordAuditEntryCommand(
            TenantId: ctx.TenantId, TenantSlug: tenant.Slug, BusinessUnitId: ctx.BusinessUnitId,
            SourceContext: "AiOrchestration", Action: succeeded ? "AiCallSucceeded" : "AiCallFailed",
            ActorUserId: ctx.UserId,
            ActorDisplayName: "AI System Call", ActorEmail: string.Empty, // see class doc — known gap
            EntityType: "AiFeature", EntityId: featureKey, EntityDescription: featureKey,
            DetailsJson: detailsJson), ct);
    }
}