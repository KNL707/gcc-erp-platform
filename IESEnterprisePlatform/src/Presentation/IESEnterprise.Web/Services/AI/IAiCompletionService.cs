namespace IESEnterprise.Web.Services.Ai;

public interface IAiCompletionService
{
    /// <summary>
    /// Sends the conversation so far plus the set of MCP tools currently
    /// available, and gets back either a plain-text reply or a request to
    /// call one specific tool with specific arguments. AiAssistOrchestrator
    /// owns the loop — this interface only knows how to talk to one LLM
    /// turn at a time, nothing about MCP, nothing about confirmation dialogs.
    /// </summary>
    Task<AiCompletionResult> CompleteAsync(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        CancellationToken ct = default);
}
public sealed record AiChatMessage(string Role, string? Content, string? ToolUseId = null, string? ToolName = null);

public sealed record AiCompletionResult(
    string? TextResponse, string? RequestedToolName, string? RequestedToolArgumentsJson, string? ToolUseId);
public sealed record AiToolDefinition(
    string Name, string Description, string JsonInputSchema);
