namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>Optional token counts from a provider completion (P3-04).</summary>
public sealed record AiTokenUsage(
    int? PromptTokens,
    int? CompletionTokens,
    int? TotalTokens);

/// <summary>User reaction to an AI suggestion after the call completed (P3-04).</summary>
public enum AiUserFeedback
{
    None = 0,
    Accepted = 1,
    Edited = 2,
    Rejected = 3,
}

/// <summary>
/// Structured record for one provider attempt. Distinct from the generic
/// audit log so dashboards can filter by feature/model/tokens/latency/feedback
/// without parsing JSON blobs.
/// </summary>
public sealed record AiTelemetryCallRecord(
    Guid TelemetryId,
    Guid TenantId,
    Guid? BusinessUnitId,
    Guid? UserId,
    string FeatureKey,
    string Provider,
    string Model,
    int? PromptTokens,
    int? CompletionTokens,
    int? TotalTokens,
    int LatencyMs,
    bool Succeeded,
    string? Error,
    DateTimeOffset OccurredAtUtc);

/// <summary>
/// P3-04 port: durable AI call + feedback telemetry.
/// Implementations live in AiOrchestration (table) and/or a no-op for hosts
/// that do not persist telemetry yet.
/// </summary>
public interface IAiTelemetrySink
{
    Task RecordCallAsync(AiTelemetryCallRecord record, CancellationToken ct = default);

    Task RecordFeedbackAsync(
        Guid telemetryId,
        Guid tenantId,
        AiUserFeedback feedback,
        string? notes = null,
        CancellationToken ct = default);
}

/// <summary>No-op sink so DI always resolves when the table is not yet wired.</summary>
public sealed class NullAiTelemetrySink : IAiTelemetrySink
{
    public Task RecordCallAsync(AiTelemetryCallRecord record, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task RecordFeedbackAsync(
        Guid telemetryId, Guid tenantId, AiUserFeedback feedback, string? notes = null, CancellationToken ct = default) =>
        Task.CompletedTask;
}
