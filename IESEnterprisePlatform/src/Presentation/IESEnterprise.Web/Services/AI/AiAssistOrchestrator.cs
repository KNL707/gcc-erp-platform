using System.Text;
using IESEnterprise.Web.Services.Ai;

public sealed class AiAssistOrchestrator(
    AiToolRegistry tools,
    IAiCompletionService completion,
    IAiWriteConfirmationService confirmation,
    IReadOnlySet<string>? allowedTools = null)
{
    private const int MaxToolCallsPerTurn = 6;
    private readonly List<AiChatMessage> _history = [];

    public IReadOnlyList<AiChatMessage> History => _history;

    /// <summary>
    /// Streaming entry point. Yields text deltas as they arrive from the LLM.
    /// Tool calls are buffered internally and only executed after the stream
    /// completes (done: true). Write-tool confirmation still blocks mid-stream
    /// when a tool call is detected — this is intentional safety, not a bug.
    /// </summary>
    public async IAsyncEnumerable<string> SendStreamAsync(
        string userMessage,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        _history.Add(new AiChatMessage("user", userMessage));

        var toolDefs = tools.ListDefinitions()
            .Where(t => allowedTools is null || allowedTools.Contains(t.Name))
            .ToList();

        for (var turn = 0; turn < MaxToolCallsPerTurn; turn++)
        {
            ct.ThrowIfCancellationRequested();

            var textBuffer = new StringBuilder();
            AiCompletionResult? pendingToolCall = null;

            // ── Consume the stream progressively ─────────────────────────────
            await foreach (var chunk in completion.StreamAsync(_history, toolDefs, ct))
            {
                if (chunk.TextDelta is not null)
                {
                    textBuffer.Append(chunk.TextDelta);
                    yield return chunk.TextDelta; // Progressive UI update
                }

                if (chunk.CompletedToolCall is not null)
                {
                    pendingToolCall = chunk.CompletedToolCall;
                }

                // IsDone signals end of this LLM turn — break out of stream loop
                if (chunk.IsDone) break;
            }

            // ── No tool call → final text response for this turn ─────────────
            if (pendingToolCall is null)
            {
                var finalText = textBuffer.Length > 0 ? textBuffer.ToString() : "(no response)";
                _history.Add(new AiChatMessage("assistant", finalText));
                yield break;
            }

            // ── Tool call received — execute it (same logic as before) ───────
            // Defense in depth: refuse tools outside the allow-list even if
            // the LLM somehow requests one.
            if (allowedTools is not null && !allowedTools.Contains(pendingToolCall.RequestedToolName!))
            {
                _history.Add(new AiChatMessage("user",
                    $"ERROR: tool '{pendingToolCall.RequestedToolName}' is not available in this panel.",
                    pendingToolCall.ToolUseId, pendingToolCall.RequestedToolName));
                continue; // Retry LLM with error context
            }

            var argsJson = pendingToolCall.RequestedToolArgumentsJson ?? "{}";
            var argsElement = System.Text.Json.JsonDocument.Parse(argsJson).RootElement;

            // Record the assistant's tool-request message in history
            _history.Add(new AiChatMessage("assistant", argsJson,
                pendingToolCall.ToolUseId, pendingToolCall.RequestedToolName));

            // Write-tool confirmation gate — blocks until user approves/rejects
            if (tools.IsWriteTool(pendingToolCall.RequestedToolName!))
            {
                var pending = new AiPendingAction(
                    pendingToolCall.RequestedToolName!,
                    DescribeAction(pendingToolCall.RequestedToolName!, argsElement),
                    argsElement);

                var approved = await confirmation.ConfirmAsync(pending, ct);
                if (!approved)
                {
                    _history.Add(new AiChatMessage("user", "User declined this action.",
                        pendingToolCall.ToolUseId, pendingToolCall.RequestedToolName));
                    continue; // Retry LLM with rejection context
                }
            }

            // Invoke the tool
            object? toolResult;
            try
            {
                toolResult = await tools.InvokeAsync(
                    pendingToolCall.RequestedToolName!, argsElement, ct);
            }
            catch (Exception ex)
            {
                toolResult = $"ERROR: {ex.Message}";
            }

            var resultJson = toolResult is string s
                ? s
                : System.Text.Json.JsonSerializer.Serialize(toolResult);

            // Feed tool result back as a user-role message for the next LLM turn
            _history.Add(new AiChatMessage("user", resultJson,
                pendingToolCall.ToolUseId, pendingToolCall.RequestedToolName));

            // Loop continues → next StreamAsync call with updated history
        }

        // Exhausted MaxToolCallsPerTurn without a final text response
        const string bail = "I wasn't able to complete this after several steps — " +
                            "please try rephrasing or breaking it into smaller requests.";
        _history.Add(new AiChatMessage("assistant", bail));
        yield return bail;
    }

    /// <summary>
    /// Backward-compatible blocking wrapper. Consumes the full stream internally
    /// and returns only the final accumulated text. Existing callers that don't
    /// need progressive updates can keep using this without changes.
    /// </summary>
    public async Task<string> SendAsync(string userMessage, CancellationToken ct = default)
    {
        var finalText = new StringBuilder();
        await foreach (var delta in SendStreamAsync(userMessage, ct))
        {
            finalText.Append(delta);
        }
        return finalText.ToString();
    }

    private static string DescribeAction(string toolName, System.Text.Json.JsonElement args) =>
        $"{toolName}({string.Join(", ", args.EnumerateObject().Select(p => $"{p.Name}={p.Value}"))})";
}