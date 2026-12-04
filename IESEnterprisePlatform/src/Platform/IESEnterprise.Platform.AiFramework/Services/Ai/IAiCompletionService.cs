namespace IESEnterprise.Platform.AiFramework.Services.Ai;

public interface IAiCompletionService
{
    /// <summary>
    /// Existing blocking completion — retained for backward compatibility.
    /// New code should prefer StreamAsync where possible.
    /// </summary>
    Task<AiCompletionResult> CompleteAsync(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        CancellationToken ct = default);

    /// <summary>
    /// Streams completion chunks progressively. Text deltas are yielded immediately;
    /// tool_calls are buffered internally and only yielded as a complete unit when
    /// the stream ends (done: true). This avoids HTTP timeouts for long generations
    /// and enables real-time UI updates per IES_Enterprise_Master_Handoff_v14 §9.
    /// </summary>
    IAsyncEnumerable<AiStreamChunk> StreamAsync(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        CancellationToken ct = default);
}

/// <summary>
/// A single chunk from a streaming completion. Exactly one of TextDelta or
/// CompletedToolCall will be non-null per chunk.
/// </summary>
public sealed record AiStreamChunk(
    string? TextDelta = null,
    AiCompletionResult? CompletedToolCall = null,
    bool IsDone = false);

// Existing records unchanged:
public sealed record AiChatMessage(string Role, string? Content, string? ToolUseId = null, string? ToolName = null);
public sealed record AiCompletionResult(
    string? TextResponse, string? RequestedToolName, string? RequestedToolArgumentsJson, string? ToolUseId,
    int? PromptTokens = null, int? CompletionTokens = null);
public sealed record AiToolDefinition(string Name, string Description, string JsonInputSchema);