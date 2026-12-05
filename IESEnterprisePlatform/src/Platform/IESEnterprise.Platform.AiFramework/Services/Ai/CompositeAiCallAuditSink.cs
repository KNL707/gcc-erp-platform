namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P3-04: decorates any <see cref="IAiCallAuditSink"/> and also writes a structured
/// telemetry row (feature, provider/model, latency; tokens when available).
/// Safe to register in Api, Web, or CRM DI without project-layer coupling.
/// </summary>
public sealed class CompositeAiCallAuditSink(
    IAiCallAuditSink inner,
    IAiTelemetrySink telemetry) : IAiCallAuditSink
{
    public async Task RecordAsync(
        string featureKey,
        AiFeatureContext ctx,
        bool succeeded,
        string modelUsed,
        TimeSpan latency,
        string? error,
        CancellationToken ct = default)
    {
        await inner.RecordAsync(featureKey, ctx, succeeded, modelUsed, latency, error, ct);

        var telemetryId = Guid.NewGuid();
        await telemetry.RecordCallAsync(new AiTelemetryCallRecord(
            TelemetryId: telemetryId,
            TenantId: ctx.TenantId,
            BusinessUnitId: ctx.BusinessUnitId == Guid.Empty ? null : ctx.BusinessUnitId,
            UserId: ctx.UserId == Guid.Empty ? null : ctx.UserId,
            FeatureKey: featureKey,
            Provider: modelUsed,
            Model: modelUsed,
            PromptTokens: null,
            CompletionTokens: null,
            TotalTokens: null,
            LatencyMs: (int)Math.Clamp(latency.TotalMilliseconds, 0, int.MaxValue),
            Succeeded: succeeded,
            Error: error,
            OccurredAtUtc: DateTimeOffset.UtcNow), ct);
    }
}
