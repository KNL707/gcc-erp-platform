namespace IESEnterprise.Platform.AiFramework.Services.Ai;

public interface IAiCompletionService
{
    Task<AiCompletionResult> CompleteAsync(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        CancellationToken ct = default);

    IAsyncEnumerable<AiStreamChunk> StreamAsync(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        CancellationToken ct = default);
}

public sealed record AiStreamChunk(
    string? TextDelta = null,
    AiCompletionResult? CompletedToolCall = null,
    bool IsDone = false);

public sealed record AiChatMessage(string Role, string? Content, string? ToolUseId = null, string? ToolName = null);

/// <summary>
/// Provider completion. <see cref="TokenUsage"/> is optional — Ollama/Claude populate when the API returns counts.
/// </summary>
public sealed record AiCompletionResult(
    string? TextResponse,
    string? RequestedToolName,
    string? RequestedToolArgumentsJson,
    string? ToolUseId,
    AiTokenUsage? TokenUsage = null);

public sealed record AiToolDefinition(string Name, string Description, string JsonInputSchema);
