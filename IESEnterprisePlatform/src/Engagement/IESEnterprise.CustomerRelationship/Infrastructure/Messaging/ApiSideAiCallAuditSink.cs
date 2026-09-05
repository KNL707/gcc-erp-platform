using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using MediatR;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

/// <summary>
/// In-process implementation of IAiCallAuditSink for AI features that run
/// INSIDE the Api process (MassTransit consumers, e.g.
/// LeadFitScoreEnrichmentConsumer) — as opposed to Web.Services.Ai's
/// AiCallAuditSink, which is HTTP-based (ApiClient -> Api) for the
/// Blazor chat-panel path where AiProviderFallbackChain runs in Web.
///
/// Calls RecordAuditEntryCommand directly via IMediator rather than over
/// HTTP, since this sink is already running in the same process as the
/// handler. This is a deliberate architectural shortcut (Option A) rather
/// than an Outbox-published event (ADR-005's normal cross-context pattern)
/// — flagged here explicitly so it isn't mistaken for the intended
/// long-term shape. Requires CustomerRelationship -> AuditLog.Application
/// project reference.
/// </summary>
public sealed class ApiSideAiCallAuditSink(
    IMediator mediator,
    ILogger<ApiSideAiCallAuditSink> logger) : IAiCallAuditSink
{
    public async Task RecordAsync(
        string featureKey,
        AiFeatureContext context,
        bool succeeded,
        string modelUsed,
        TimeSpan latency,
        string? error,
        CancellationToken ct = default)
    {
        var tenantSlug = string.IsNullOrWhiteSpace(context.TenantSlug)
            ? context.TenantId.ToString()
            : context.TenantSlug;
        var actorDisplayName = string.IsNullOrWhiteSpace(context.ActorDisplayName)
            ? "Unknown"
            : context.ActorDisplayName;
        var actorEmail = context.ActorEmail ?? string.Empty;

        try
        {
            await mediator.Send(new RecordAuditEntryCommand(
                context.TenantId, tenantSlug, context.BusinessUnitId,
                SourceContext: "AiFeature",
                Action: succeeded ? $"ai.{featureKey}.succeeded" : $"ai.{featureKey}.failed",
                ActorUserId: context.UserId,
                ActorDisplayName: actorDisplayName,
                ActorEmail: actorEmail,
                EntityType: "AiFeatureCall",
                EntityId: featureKey,
                EntityDescription: $"model={modelUsed}, latencyMs={(int)latency.TotalMilliseconds}" +
                                    (error is null ? "" : $", error={error}")),
                ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "ApiSideAiCallAuditSink: failed to record audit entry for {FeatureKey} " +
                "(succeeded={Succeeded}, model={Model}) — the underlying AI call's own " +
                "result is unaffected by this failure.",
                featureKey, succeeded, modelUsed);
        }
    }
}