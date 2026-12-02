using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.Platform.AiFramework.Services.Ai
{
    public sealed class OllamaCompletionService(IHttpClientFactory factory, IConfiguration config) : IAiCompletionService
    {
        private readonly HttpClient _http = factory.CreateClient("ollama");
        private readonly string _model = config["Ai:OllamaModel"] ?? "qwen3.5:9b";
        private readonly string _baseUrl = config["Ai:OllamaBaseUrl"] ?? "http://localhost:11434";

        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

        // ── Blocking (backward-compatible, unchanged logic) ───────────────────────
        public async Task<AiCompletionResult> CompleteAsync(
            IReadOnlyList<AiChatMessage> history,
            IReadOnlyList<AiToolDefinition> availableTools,
            CancellationToken ct = default)
        {
            var request = new OllamaChatRequest(_model, BuildMessages(history),
                availableTools.Count > 0 ? BuildTools(availableTools) : null, Stream: false);

            using var response = await _http.PostAsJsonAsync($"{_baseUrl}/api/chat", request, ct);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadFromJsonAsync<OllamaChatResponse>(JsonOpts, ct);
            return MapToResult(body);
        }

        // ── Streaming (NEW) ───────────────────────────────────────────────────────
        public async IAsyncEnumerable<AiStreamChunk> StreamAsync(
            IReadOnlyList<AiChatMessage> history,
            IReadOnlyList<AiToolDefinition> availableTools,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            var request = new OllamaChatRequest(_model, BuildMessages(history),
                availableTools.Count > 0 ? BuildTools(availableTools) : null, Stream: true);

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/chat")
            {
                Content = JsonContent.Create(request, options: JsonOpts)
            };

            // ResponseHeadersRead prevents buffering the entire response before streaming begins
            using var response = await _http.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(stream, Encoding.UTF8);

            // Tool-call accumulator: Ollama streams tool_calls as partial JSON deltas
            // across multiple NDJSON lines. Buffer until done:true, then yield once.
            var toolCallBuffer = new StringBuilder();
            var hasToolCall = false;
            string? pendingToolName = null;

            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var line = await reader.ReadLineAsync(ct);
                if (line is null) break;           // EOF — replaces EndOfStream check
                if (string.IsNullOrWhiteSpace(line)) continue;

                OllamaStreamChunk? chunk;
                try { chunk = JsonSerializer.Deserialize<OllamaStreamChunk>(line, JsonOpts); }
                catch { continue; } // skip malformed lines defensively

                if (chunk is null) continue;

                // Yield text deltas immediately for progressive UI rendering
                if (!string.IsNullOrEmpty(chunk.Message?.Content))
                    yield return new AiStreamChunk(TextDelta: chunk.Message.Content);

                // Accumulate tool-call deltas silently — do NOT yield yet
                if (chunk.Message?.ToolCalls is { Count: > 0 })
                {
                    hasToolCall = true;
                    foreach (var tc in chunk.Message.ToolCalls)
                    {
                        pendingToolName ??= tc.Function?.Name;
                        if (tc.Function?.Arguments is not null)
                        {
                            toolCallBuffer.Clear();
                            toolCallBuffer.Append(JsonSerializer.Serialize(tc.Function.Arguments, JsonOpts));
                        }
                    }
                }

                // Stream complete — flush any buffered tool call as a single unit
                if (chunk.Done)
                {
                    if (hasToolCall && pendingToolName is not null)
                    {
                        yield return new AiStreamChunk(
                            CompletedToolCall: new AiCompletionResult(
                                TextResponse: null,
                                RequestedToolName: pendingToolName,
                                RequestedToolArgumentsJson: toolCallBuffer.ToString(),
                                ToolUseId: Guid.NewGuid().ToString("N")),
                            IsDone: true);
                    }
                    else
                    {
                        yield return new AiStreamChunk(IsDone: true);
                    }
                    yield break;
                }
            }

            // Defensive: if stream ended without done:true (connection drop),
            // still flush accumulated tool call so the orchestrator doesn't stall.
            if (hasToolCall && pendingToolName is not null)
            {
                yield return new AiStreamChunk(
                    CompletedToolCall: new AiCompletionResult(
                        TextResponse: null,
                        RequestedToolName: pendingToolName,
                        RequestedToolArgumentsJson: toolCallBuffer.ToString(),
                        ToolUseId: Guid.NewGuid().ToString("N")),
                    IsDone: true);
            }
        }

        // ── Shared helpers (unchanged) ────────────────────────────────────────────
        private static AiCompletionResult MapToResult(OllamaChatResponse? body)
        {
            var toolCall = body?.Message?.ToolCalls?.FirstOrDefault();
            if (toolCall is not null)
            {
                var syntheticId = Guid.NewGuid().ToString("N");
                var argsJson = JsonSerializer.Serialize(toolCall.Function.Arguments);
                return new AiCompletionResult(null, toolCall.Function.Name, argsJson, syntheticId);
            }
            return new AiCompletionResult(body?.Message?.Content, null, null, null);
        }

        private static List<OllamaMessage> BuildMessages(IReadOnlyList<AiChatMessage> history)
        {
            var messages = new List<OllamaMessage>();
            foreach (var m in history)
            {
                if (m.ToolName is not null && m.Role == "assistant")
                {
                    var argsElement = JsonDocument.Parse(m.Content ?? "{}").RootElement;
                    messages.Add(new OllamaMessage("assistant", "", new List<OllamaToolCall>
                    {
                        new(new OllamaFunctionCall(m.ToolName, argsElement))
                    }));
                }
                else if (m.ToolName is not null && (m.Role == "user" || m.Role == "tool"))
                {
                    messages.Add(new OllamaMessage("tool", m.Content ?? "", null));
                }
                else
                {
                    messages.Add(new OllamaMessage(m.Role, m.Content ?? "", null));
                }
            }
            return messages;
        }

        private static List<OllamaToolSpec> BuildTools(IReadOnlyList<AiToolDefinition> tools) =>
            tools.Select(t => new OllamaToolSpec("function", new OllamaFunctionSpec(
                t.Name, t.Description, JsonDocument.Parse(t.JsonInputSchema).RootElement))).ToList();

        // ── DTOs ──────────────────────────────────────────────────────────────────
        private sealed record OllamaChatRequest(
            string Model, List<OllamaMessage> Messages, List<OllamaToolSpec>? Tools, bool Stream);

        private sealed record OllamaMessage(
            [property: JsonPropertyName("role")] string Role,
            [property: JsonPropertyName("content")] string Content,
            [property: JsonPropertyName("tool_calls")] List<OllamaToolCall>? ToolCalls);

        private sealed record OllamaToolCall(
            [property: JsonPropertyName("function")] OllamaFunctionCall Function);

        private sealed record OllamaFunctionCall(
            [property: JsonPropertyName("name")] string Name,
            [property: JsonPropertyName("arguments")] JsonElement Arguments);

        private sealed record OllamaToolSpec(
            [property: JsonPropertyName("type")] string Type,
            [property: JsonPropertyName("function")] OllamaFunctionSpec Function);

        private sealed record OllamaFunctionSpec(
            [property: JsonPropertyName("name")] string Name,
            [property: JsonPropertyName("description")] string Description,
            [property: JsonPropertyName("parameters")] JsonElement Parameters);

        // Blocking response DTOs (unchanged)
        private sealed record OllamaChatResponse(
            [property: JsonPropertyName("message")] OllamaResponseMessage Message,
            [property: JsonPropertyName("done")] bool Done);

        private sealed record OllamaResponseMessage(
            [property: JsonPropertyName("role")] string Role,
            [property: JsonPropertyName("content")] string? Content,
            [property: JsonPropertyName("tool_calls")] List<OllamaResponseToolCall>? ToolCalls);

        private sealed record OllamaResponseToolCall(
            [property: JsonPropertyName("function")] OllamaFunctionCall Function);

        // NEW: Streaming chunk DTO — mirrors Ollama's NDJSON line shape
        private sealed record OllamaStreamChunk(
            [property: JsonPropertyName("message")] OllamaResponseMessage? Message,
            [property: JsonPropertyName("done")] bool Done);
    }
}