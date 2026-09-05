namespace IESEnterprise.Platform.AiFramework.Services.Ai;

// ─────────────────────────────────────────────────────────────────────────
// Session F1 — AI Feature Framework
//
// Template-method base every concrete AI feature (Lead Fit Score in
// Track A, Workspace Ask in Track W, Agent Workflow proposals in Track AG)
// derives from. A concrete feature only has to supply three things:
//   1. FeatureKey            — stable audit-log identifier
//   2. BuildMessages()       — turn TInput into the chat history the LLM sees
//   3. ParseResult()         — turn the raw AiCompletionResult into TOutput
// BuildTools() is optional — most single-shot features need zero tools;
// override it only if the feature needs the LLM to call something.
//
// This class does NOT stream. If a future feature genuinely needs
// progressive UI updates it should NOT derive from this — that's what
// AiAssistOrchestrator already does, and this session does not change that.
// ─────────────────────────────────────────────────────────────────────────

/// <summary>
/// Base implementation of <see cref="IAiFeature{TInput,TOutput}"/> that
/// handles provider fallback, timing, and error-to-result translation so
/// concrete features only implement the feature-specific parts.
/// </summary>
public abstract class AbstractAiFeature<TInput, TOutput>(
    AiProviderFallbackChain fallbackChain) : IAiFeature<TInput, TOutput>
{
    public abstract string FeatureKey { get; }

    public async Task<AiFeatureResult<TOutput>> RunAsync(
        TInput input, AiFeatureContext ctx, CancellationToken ct = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var messages = BuildMessages(input, ctx);
        var tools = BuildTools(input, ctx);

        var chainResult = await fallbackChain.CompleteAsync(FeatureKey, ctx, messages, tools, ct);
        sw.Stop();

        // Every provider failed — surface the chain's own error, do not
        // attempt to parse a null completion.
        if (!chainResult.Succeeded || chainResult.Completion is null)
        {
            return new AiFeatureResult<TOutput>(
                default, 0m, chainResult.ModelUsed, sw.Elapsed, false, chainResult.Error);
        }

        // A provider responded, but the response might still not be
        // parseable into TOutput (malformed JSON, unexpected shape, etc.) —
        // this is a normal, expected failure mode, not a bug, so it's
        // caught here rather than left to bubble up as an unhandled
        // exception from RunAsync.
        try
        {
            var (value, confidence) = ParseResult(chainResult.Completion, input, ctx);
            return new AiFeatureResult<TOutput>(
                value, confidence, chainResult.ModelUsed, sw.Elapsed, true, null);
        }
        catch (Exception ex)
        {
            return new AiFeatureResult<TOutput>(
                default, 0m, chainResult.ModelUsed, sw.Elapsed, false,
                $"Response parsing failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Build the chat history the LLM sees for this call. Typically a single
    /// system/user-style message constructed from <paramref name="input"/> —
    /// this is NOT a multi-turn conversation; each RunAsync call is
    /// stateless (no shared _history like AiAssistOrchestrator has).
    /// </summary>
    protected abstract IReadOnlyList<AiChatMessage> BuildMessages(TInput input, AiFeatureContext ctx);

    /// <summary>
    /// Tools the LLM may call while producing this result. Empty by default —
    /// most single-shot features (scoring, summarizing) need none. Override
    /// only if the feature genuinely needs the model to look something up
    /// mid-generation.
    /// </summary>
    protected virtual IReadOnlyList<AiToolDefinition> BuildTools(TInput input, AiFeatureContext ctx) =>
        Array.Empty<AiToolDefinition>();

    /// <summary>
    /// Parse the provider's raw response into a typed TOutput, plus a
    /// 0.0–1.0 confidence value whose meaning is entirely feature-specific.
    /// Throwing here is expected and safe — RunAsync catches it and turns
    /// it into a Succeeded=false result with the exception message as Error.
    /// </summary>
    protected abstract (TOutput Value, decimal Confidence) ParseResult(
        AiCompletionResult completion, TInput input, AiFeatureContext ctx);
}