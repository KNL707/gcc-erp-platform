using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P2-10: Ollama completion with configurable model, num_ctx, timeout, concurrency, and graceful degrade.
/// </summary>
public sealed class OllamaCompletionService : IAiCompletionService, IDisposable
{
    private readonly HttpClient _http;
    private readonly OllamaOptions _options;
    private readonly ILogger<OllamaCompletionService> _logger;
    private readonly SemaphoreSlim _concurrency;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public OllamaCompletionService(
        IHttpClientFactory factory,
        IConfiguration config,
        ILogger<OllamaCompletionService> logger)
    {
        _logger = logger;
        _options = BindOptions(config);
        _http = factory.CreateClient("ollama");

        var timeoutSeconds = Math.Clamp(_options.TimeoutSeconds, 10, 600);
        _http.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        var max = _options.MaxConcurrentRequests;
        _concurrency = max > 0
            ? new SemaphoreSlim(max, max)
            : new SemaphoreSlim(int.MaxValue, int.MaxValue);
    }

    private static OllamaOptions BindOptions(IConfiguration config)
    {
        var opts = new OllamaOptions();
        config.GetSection(OllamaOptions.SectionName).Bind(opts);

        var legacyModel = config["Ai:OllamaModel"];
        if (!string.IsNullOrWhiteSpace(legacyModel))
            opts.Model = legacyModel;

        var legacyBase = config["Ai:OllamaBaseUrl"];
        if (!string.IsNullOrWhiteSpace(legacyBase))
            opts.BaseUrl = legacyBase;

        if (string.IsNullOrWhiteSpace(opts.Model))
            opts.Model = "qwen3.5:9b";
        if (string.IsNullOrWhiteSpace(opts.BaseUrl))
            opts.BaseUrl = "http://localhost:11434";

        // Floor num_ctx for tool-heavy agent chat (40 tool schemas need headroom).
        if (opts.NumCtx < 16384)
            opts.NumCtx = 32768;

        return opts;
    }

    public async Task<AiCompletionResult> CompleteAsync(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        CancellationToken ct = default)
    {
        await _concurrency.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var request = BuildRequest(history, availableTools, stream: false);
            using var response = await _http.PostAsJsonAsync(ChatUrl, request, JsonOpts, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                throw new HttpRequestException(
                    $"Ollama chat failed {(int)response.StatusCode} {response.ReasonPhrase}: {Truncate(err, 800)}");
            }

            var body = await response.Content.ReadFromJsonAsync<OllamaChatResponse>(JsonOpts, ct).ConfigureAwait(false);
            return MapToResult(body);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (_options.GracefulDegradeWhenUnavailable)
        {
            _logger.LogWarning(ex,
                "Ollama unavailable (model={Model}, base={BaseUrl}) — graceful degrade.",
                _options.Model, _options.BaseUrl);
            return new AiCompletionResult(
                TextResponse: $"The local AI model ({_options.Model}) is unavailable: {ex.Message}. No action was taken.",
                RequestedToolName: null,
                RequestedToolArgumentsJson: null,
                ToolUseId: null);
        }
        finally
        {
            _concurrency.Release();
        }
    }

    public async IAsyncEnumerable<AiStreamChunk> StreamAsync(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        await _concurrency.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var enumerator = StreamCoreAsync(history, availableTools, ct).GetAsyncEnumerator(ct);
            while (true)
            {
                bool moved;
                Exception? moveError = null;
                try
                {
                    moved = await enumerator.MoveNextAsync();
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (_options.GracefulDegradeWhenUnavailable)
                {
                    moveError = ex;
                    moved = false;
                }

                if (moveError is not null)
                {
                    _logger.LogWarning(moveError,
                        "Ollama stream failed (model={Model}) — graceful degrade.", _options.Model);
                    yield return new AiStreamChunk(
                        TextDelta: $"The local AI model ({_options.Model}) failed or timed out: {moveError.Message}. " +
                                  "Check Ollama (ollama serve) and NumCtx. No action was taken.");
                    yield return new AiStreamChunk(IsDone: true);
                    yield break;
                }

                if (!moved)
                    break;

                yield return enumerator.Current;
            }
        }
        finally
        {
            _concurrency.Release();
        }
    }

    private async IAsyncEnumerable<AiStreamChunk> StreamCoreAsync(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var request = BuildRequest(history, availableTools, stream: true);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, ChatUrl)
        {
            Content = JsonContent.Create(request, options: JsonOpts)
        };

        using var response = await _http.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            _logger.LogError(
                "Ollama /api/chat {Status}: {Body} (model={Model}, tools={ToolCount}, messages={MsgCount}, num_ctx={NumCtx})",
                (int)response.StatusCode, Truncate(err, 1500), _options.Model, availableTools.Count, history.Count, _options.NumCtx);
            throw new HttpRequestException(
                $"Ollama chat failed {(int)response.StatusCode} {response.ReasonPhrase}: {Truncate(err, 800)}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var toolCallBuffer = new StringBuilder();
        var hasToolCall = false;
        string? pendingToolName = null;
        var sawAnyContent = false;

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (line is null) break;
            if (string.IsNullOrWhiteSpace(line)) continue;

            OllamaStreamChunk? chunk;
            try { chunk = JsonSerializer.Deserialize<OllamaStreamChunk>(line, JsonOpts); }
            catch { continue; }
            if (chunk is null) continue;

            if (!string.IsNullOrEmpty(chunk.Message?.Content))
            {
                sawAnyContent = true;
                yield return new AiStreamChunk(TextDelta: chunk.Message.Content);
            }

            if (chunk.Message?.ToolCalls is { Count: > 0 })
            {
                hasToolCall = true;
                foreach (var tc in chunk.Message.ToolCalls)
                {
                    pendingToolName ??= tc.Function?.Name;
                    if (tc.Function?.Arguments is not null)
                    {
                        toolCallBuffer.Clear();
                        if (tc.Function.Arguments.ValueKind == JsonValueKind.String)
                            toolCallBuffer.Append(tc.Function.Arguments.GetString() ?? "{}");
                        else
                            toolCallBuffer.Append(JsonSerializer.Serialize(tc.Function.Arguments, JsonOpts));
                    }
                }
            }

            if (chunk.Done)
            {
                if (hasToolCall && pendingToolName is not null)
                {
                    yield return new AiStreamChunk(
                        CompletedToolCall: new AiCompletionResult(
                            TextResponse: null,
                            RequestedToolName: pendingToolName,
                            RequestedToolArgumentsJson: toolCallBuffer.Length > 0 ? toolCallBuffer.ToString() : "{}",
                            ToolUseId: Guid.NewGuid().ToString("N")),
                        IsDone: true);
                }
                else
                {
                    if (!sawAnyContent)
                    {
                        yield return new AiStreamChunk(
                            TextDelta: "The model returned an empty reply (no text and no tool call). Try a new chat.");
                    }
                    yield return new AiStreamChunk(IsDone: true);
                }
                yield break;
            }
        }

        if (hasToolCall && pendingToolName is not null)
        {
            yield return new AiStreamChunk(
                CompletedToolCall: new AiCompletionResult(
                    TextResponse: null,
                    RequestedToolName: pendingToolName,
                    RequestedToolArgumentsJson: toolCallBuffer.Length > 0 ? toolCallBuffer.ToString() : "{}",
                    ToolUseId: Guid.NewGuid().ToString("N")),
                IsDone: true);
        }
        else if (!sawAnyContent)
        {
            yield return new AiStreamChunk(
                TextDelta: "The model stream ended without content. Please try again or start a new chat.");
            yield return new AiStreamChunk(IsDone: true);
        }
    }

    private string ChatUrl
    {
        get
        {
            var baseUrl = _options.BaseUrl.TrimEnd('/');
            return $"{baseUrl}/api/chat";
        }
    }

    private OllamaChatRequest BuildRequest(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        bool stream)
    {
        var options = new Dictionary<string, object>
        {
            ["num_ctx"] = Math.Clamp(_options.NumCtx, 512, 131072)
        };

        bool? think = _options.SendThink ? false : null;

        return new OllamaChatRequest(
            _options.Model,
            BuildMessages(history),
            availableTools.Count > 0 ? BuildTools(availableTools) : null,
            stream,
            options,
            Think: think);
    }

    private static string Truncate(string? s, int max)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s.Length <= max ? s : s[..max] + "…";
    }

    private static AiCompletionResult MapToResult(OllamaChatResponse? body)
    {
        AiTokenUsage? usage = null;
        if (body?.PromptEvalCount is int || body?.EvalCount is int)
        {
            var prompt = body?.PromptEvalCount;
            var completion = body?.EvalCount;
            int? total = prompt is int pp && completion is int cc ? pp + cc : prompt ?? completion;
            usage = new AiTokenUsage(prompt, completion, total);
        }

        var toolCall = body?.Message?.ToolCalls?.FirstOrDefault();
        if (toolCall is not null)
        {
            var syntheticId = Guid.NewGuid().ToString("N");
            string argsJson;
            if (toolCall.Function.Arguments.ValueKind == JsonValueKind.String)
                argsJson = toolCall.Function.Arguments.GetString() ?? "{}";
            else
                argsJson = JsonSerializer.Serialize(toolCall.Function.Arguments);
            return new AiCompletionResult(null, toolCall.Function.Name, argsJson, syntheticId, usage);
        }
        return new AiCompletionResult(body?.Message?.Content, null, null, null, usage);
    }

    private static List<OllamaMessage> BuildMessages(IReadOnlyList<AiChatMessage> history)
    {
        var messages = new List<OllamaMessage>();
        foreach (var m in history)
        {
            if (m.ToolName is not null && m.Role == "assistant")
            {
                JsonElement argsElement;
                try
                {
                    argsElement = JsonDocument.Parse(string.IsNullOrWhiteSpace(m.Content) ? "{}" : m.Content).RootElement.Clone();
                }
                catch
                {
                    argsElement = JsonDocument.Parse("{}").RootElement.Clone();
                }

                messages.Add(new OllamaMessage("assistant", "", new List<OllamaToolCall>
                {
                    new(new OllamaFunctionCall(m.ToolName, argsElement))
                }));
            }
            else if (m.ToolName is not null && (m.Role == "user" || m.Role == "tool"))
            {
                // Cap huge tool results so multi-turn history stays under context.
                var content = m.Content ?? "";
                if (content.Length > 4000)
                    content = content[..4000] + "\n[truncated]";
                messages.Add(new OllamaMessage("tool", content, null));
            }
            else
            {
                messages.Add(new OllamaMessage(m.Role, m.Content ?? "", null));
            }
        }
        return messages;
    }

    /// <summary>
    /// Builds Ollama tool specs. Descriptions are truncated; when many tools are present,
    /// parameter schemas are slimmed to type+property names only so the prompt fits num_ctx.
    /// </summary>
    private List<OllamaToolSpec> BuildTools(IReadOnlyList<AiToolDefinition> tools)
    {
        var maxDesc = Math.Clamp(_options.MaxToolDescriptionChars, 40, 2000);
        // With 15+ tools, full schemas blow qwen 9b default windows — send slim schemas.
        var slim = tools.Count >= 15;

        return tools.Select(t =>
        {
            var desc = Truncate(t.Description ?? t.Name, maxDesc);
            JsonElement parameters;
            try
            {
                var raw = string.IsNullOrWhiteSpace(t.JsonInputSchema)
                    ? "{\"type\":\"object\",\"properties\":{}}"
                    : t.JsonInputSchema;
                using var doc = JsonDocument.Parse(raw);
                parameters = slim ? SlimSchema(doc.RootElement) : doc.RootElement.Clone();
            }
            catch
            {
                parameters = JsonDocument.Parse("{\"type\":\"object\",\"properties\":{}}").RootElement.Clone();
            }

            return new OllamaToolSpec("function", new OllamaFunctionSpec(t.Name, desc, parameters));
        }).ToList();
    }

    /// <summary>Keeps type, property names, and required — drops long nested descriptions.</summary>
    private static JsonElement SlimSchema(JsonElement root)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WritePropertyName("properties");
            writer.WriteStartObject();
            if (root.TryGetProperty("properties", out var props) && props.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in props.EnumerateObject())
                {
                    writer.WritePropertyName(p.Name);
                    writer.WriteStartObject();
                    if (p.Value.TryGetProperty("type", out var ty))
                        writer.WriteString("type", ty.GetString() ?? "string");
                    else
                        writer.WriteString("type", "string");
                    writer.WriteEndObject();
                }
            }
            writer.WriteEndObject();
            if (root.TryGetProperty("required", out var req) && req.ValueKind == JsonValueKind.Array)
            {
                writer.WritePropertyName("required");
                req.WriteTo(writer);
            }
            writer.WriteEndObject();
        }

        return JsonDocument.Parse(stream.ToArray()).RootElement.Clone();
    }

    public void Dispose() => _concurrency.Dispose();

    private sealed record OllamaChatRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] List<OllamaMessage> Messages,
        [property: JsonPropertyName("tools")] List<OllamaToolSpec>? Tools,
        [property: JsonPropertyName("stream")] bool Stream,
        [property: JsonPropertyName("options")] Dictionary<string, object>? Options,
        [property: JsonPropertyName("think")] bool? Think = null);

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

    private sealed record OllamaChatResponse(
        [property: JsonPropertyName("message")] OllamaResponseMessage Message,
        [property: JsonPropertyName("done")] bool Done,
        [property: JsonPropertyName("prompt_eval_count")] int? PromptEvalCount = null,
        [property: JsonPropertyName("eval_count")] int? EvalCount = null);

    private sealed record OllamaResponseMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string? Content,
        [property: JsonPropertyName("tool_calls")] List<OllamaResponseToolCall>? ToolCalls);

    private sealed record OllamaResponseToolCall(
        [property: JsonPropertyName("function")] OllamaFunctionCall Function);

    private sealed record OllamaStreamChunk(
        [property: JsonPropertyName("message")] OllamaResponseMessage? Message,
        [property: JsonPropertyName("done")] bool Done);
}
