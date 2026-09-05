namespace IESEnterprise.Platform.AiFramework.Services.Ai;

// ─────────────────────────────────────────────────────────────────────────
// Session F1 — AI Feature Framework
//
// This is the shared contract every future AI capability (Lead Fit Score
// in Track A, Workspace Ask in Track W, Agent Workflow proposals in
// Track AG) is built against, instead of each one hand-rolling its own
// call to IAiCompletionService the way AiAssistOrchestrator currently does.
//
// AiAssistOrchestrator itself is NOT touched by this session — it keeps
// its existing direct-streaming chat behaviour unchanged. This framework
// is for structured, non-streaming, single-shot AI calls that need a
// typed result, a confidence score, and an audit trail.
// ─────────────────────────────────────────────────────────────────────────


/// <summary>
/// Uniform result envelope for every AI feature call. <paramref name="Succeeded"/>
/// is false whenever every registered provider failed or the result could not
/// be parsed into <typeparamref name="T"/> — callers must always check this
/// before trusting <see cref="Value"/>.
/// </summary>
public sealed record AiFeatureResult<T>(
    T? Value,
    decimal Confidence,
    string ModelUsed,
    TimeSpan Elapsed,
    bool Succeeded,
    string? Error);

/// <summary>
/// One AI-backed capability. Implementations are typically derived from
/// <see cref="AbstractAiFeature{TInput,TOutput}"/> rather than implemented
/// directly — see that class for the template-method shape every feature
/// (Fit Score, Ask, Workflow proposal, etc.) actually fills in.
/// </summary>
public interface IAiFeature<TInput, TOutput>
{
    /// <summary>
    /// Short, stable identifier for this feature — used as the audit-log
    /// key (Session F2) and for log correlation. Example: "lead-fit-score",
    /// "workspace-ask", "agent-workflow-propose". Must not change once a
    /// feature ships, since audit history keys off it.
    /// </summary>
    string FeatureKey { get; }

    Task<AiFeatureResult<TOutput>> RunAsync(TInput input, AiFeatureContext ctx, CancellationToken ct = default);
}

/// <summary>
/// Session F2 implements this against a real persistence/audit store.
/// Session F1 only defines the contract and calls it from
/// <see cref="AiProviderFallbackChain"/> — every provider attempt (success
/// AND failure, so the fallback path itself is auditable) is recorded here.
///
/// F1 does NOT register a concrete implementation of this interface in DI.
/// Nothing in F1 resolves <see cref="AiProviderFallbackChain"/> at runtime,
/// so this is safe to leave unimplemented until F2 lands — but any session
/// building on top of F1 (A2, W-track, AG-track) must confirm F2 has shipped
/// first, or DI resolution of AiProviderFallbackChain will throw.
/// </summary>
public interface IAiCallAuditSink
{
    Task RecordAsync(
        string featureKey,
        AiFeatureContext ctx,
        bool succeeded,
        string modelUsed,
        TimeSpan latency,
        string? error,
        CancellationToken ct = default);
}