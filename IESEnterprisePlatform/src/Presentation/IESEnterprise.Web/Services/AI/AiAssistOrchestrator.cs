using System.Text.Json;

namespace IESEnterprise.Web.Services.Ai;

/// <summary>
/// Owns one chat conversation for one panel instance. Loops: ask Claude ->
/// if it wants a tool, check read/write via AiToolRegistry -> writes go
/// through IAiWriteConfirmationService (AI-2) before executing, reads run
/// immediately -> feed the result back -> repeat until Claude returns plain
/// text. Registered Scoped — one instance per circuit is fine for a first
/// version; a real multi-panel-per-page scenario may need one per panel
/// instance instead (transient + manual construction), not addressed here.
/// </summary>
public sealed class AiAssistOrchestrator(
    AiToolRegistry tools,
    IAiCompletionService completion,
    IAiWriteConfirmationService confirmation)
{
    private const int MaxToolCallsPerTurn = 6; // safety bound — never let a bad loop run unbounded

    private readonly List<AiChatMessage> _history = [];

    public IReadOnlyList<AiChatMessage> History => _history;

    public async Task<string> SendAsync(string userMessage, CancellationToken ct = default)
    {
        _history.Add(new AiChatMessage("user", userMessage));

        var toolDefs = tools.ListDefinitions();

        for (var i = 0; i < MaxToolCallsPerTurn; i++)
        {
            var result = await completion.CompleteAsync(_history, toolDefs, ct);

            if (result.RequestedToolName is null)
            {
                var finalText = result.TextResponse ?? "(no response)";
                _history.Add(new AiChatMessage("assistant", finalText));
                return finalText;
            }

            var argsJson = result.RequestedToolArgumentsJson ?? "{}";
            var argsElement = JsonDocument.Parse(argsJson).RootElement;

            // Record the tool_use exactly as Claude issued it — required for
            // the next turn's history to be valid per Anthropic's protocol.
            _history.Add(new AiChatMessage("assistant", argsJson, result.ToolUseId, result.RequestedToolName));

            if (tools.IsWriteTool(result.RequestedToolName))
            {
                var pending = new AiPendingAction(result.RequestedToolName,
                    DescribeAction(result.RequestedToolName, argsElement), argsElement);

                var approved = await confirmation.ConfirmAsync(pending, ct);
                if (!approved)
                {
                    // Tell Claude the user declined — as a tool_result, not
                    // an error — so it can respond sensibly, not retry blindly.
                    _history.Add(new AiChatMessage("user", "User declined this action.", result.ToolUseId, result.RequestedToolName));
                    continue;
                }
            }

            object? toolResult;
            try
            {
                toolResult = await tools.InvokeAsync(result.RequestedToolName, argsElement, ct);
            }
            catch (Exception ex)
            {
                // Feed the real error back to Claude as the tool_result — it
                // can read a CrmDomainException message (e.g. the stage-gate
                // one) and react, same as a human reading an error banner.
                toolResult = $"ERROR: {ex.Message}";
            }

            var resultJson = toolResult is string s ? s : JsonSerializer.Serialize(toolResult);
            _history.Add(new AiChatMessage("user", resultJson, result.ToolUseId, result.RequestedToolName));
        }

        const string bail = "I wasn't able to complete this after several steps — please try rephrasing or breaking it into smaller requests.";
        _history.Add(new AiChatMessage("assistant", bail));
        return bail;
    }

    private static string DescribeAction(string toolName, JsonElement args) =>
        $"{toolName}({string.Join(", ", args.EnumerateObject().Select(p => $"{p.Name}={p.Value}"))})";
}