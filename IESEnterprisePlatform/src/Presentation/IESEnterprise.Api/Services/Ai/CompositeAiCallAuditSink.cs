using IESEnterprise.Platform.AiFramework.Services.Ai;

namespace IESEnterprise.Api.Services.Ai;

/// <summary>
/// P3-04: decorates the existing audit sink and also writes a structured
/// telemetry row (feature, provider/model, latency; tokens when available).
/// Register in Program.cs instead of (or wrapping) AiCallAuditSink alone:
///   services.AddScoped<AiCallAuditSink>();
///   services.AddScoped<IAiCallAuditSink>(sp => new CompositeAiCallAuditSink(
///       sp.GetRequiredService<AiCallAuditSink>(),
///       sp.GetService<IAiTelemetrySink>() ?? new NullAiTelemetrySink()));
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
        var provider = modelUsed;
        // modelUsed is often the CLR type name today; keep both columns populated.
        await telemetry.RecordCallAsync(new AiTelemetryCallRecord(
            TelemetryId: telemetryId,
            TenantId: ctx.TenantId,
            BusinessUnitId: ctx.BusinessUnitId == Guid.Empty ? null : ctx.BusinessUnitId,
            UserId: ctx.UserId == Guid.Empty ? null : ctx.UserId,
            FeatureKey: featureKey,
            Provider: provider,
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
