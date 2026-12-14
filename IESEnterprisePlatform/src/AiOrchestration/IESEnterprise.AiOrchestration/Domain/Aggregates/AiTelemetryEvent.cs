namespace IESEnterprise.AiOrchestration.Domain.Aggregates;

/// <summary>
/// P3-04: one row per AI provider attempt (and later user feedback).
/// Schema: aiorch (tenant-scoped via AiOrchestrationDbContext).
/// </summary>
public sealed class AiTelemetryEvent
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid? BusinessUnitId { get; private set; }
    public Guid? UserId { get; private set; }

    public string FeatureKey { get; private set; } = null!;
    public string Provider { get; private set; } = null!;
    public string Model { get; private set; } = null!;

    public int? PromptTokens { get; private set; }
    public int? CompletionTokens { get; private set; }
    public int? TotalTokens { get; private set; }
    public int LatencyMs { get; private set; }

    public bool Succeeded { get; private set; }
    public string? Error { get; private set; }

    /// <summary>0=None, 1=Accepted, 2=Edited, 3=Rejected (matches AiUserFeedback).</summary>
    public int Feedback { get; private set; }
    public string? FeedbackNotes { get; private set; }
    public DateTimeOffset? FeedbackAtUtc { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }

    /// <summary>Optional link to audit/workflow correlation when known.</summary>
    public Guid? AiCorrelationId { get; private set; }

    private AiTelemetryEvent() { }

    public static AiTelemetryEvent Create(
        Guid tenantId,
        Guid? businessUnitId,
        Guid? userId,
        string featureKey,
        string provider,
        string model,
        int? promptTokens,
        int? completionTokens,
        int? totalTokens,
        int latencyMs,
        bool succeeded,
        string? error,
        DateTimeOffset? occurredAtUtc = null,
        Guid? id = null,
        Guid? aiCorrelationId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(featureKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);

        return new AiTelemetryEvent
        {
            Id = id is { } g && g != Guid.Empty ? g : Guid.NewGuid(),
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            UserId = userId,
            FeatureKey = featureKey.Trim(),
            Provider = provider.Trim(),
            Model = string.IsNullOrWhiteSpace(model) ? provider.Trim() : model.Trim(),
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
            TotalTokens = totalTokens ?? (promptTokens is null && completionTokens is null
                ? null
                : (promptTokens ?? 0) + (completionTokens ?? 0)),
            LatencyMs = latencyMs < 0 ? 0 : latencyMs,
            Succeeded = succeeded,
            Error = error,
            Feedback = 0,
            OccurredAtUtc = occurredAtUtc ?? DateTimeOffset.UtcNow,
            AiCorrelationId = aiCorrelationId,
        };
    }

    public void ApplyFeedback(int feedback, string? notes)
    {
        if (feedback is < 0 or > 3)
            throw new ArgumentOutOfRangeException(nameof(feedback), "Feedback must be 0–3 (None/Accepted/Edited/Rejected).");

        Feedback = feedback;
        FeedbackNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        FeedbackAtUtc = DateTimeOffset.UtcNow;
    }
}
