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
/// Binds from <c>Ai:Ollama</c> (and legacy <c>Ai:OllamaModel</c> / <c>Ai:OllamaBaseUrl</c>).
/// </summary>
public sealed class OllamaCompletionService : IAiCompletionService, IDisposable
{
    private readonly HttpClient _http;
    private readonly OllamaOptions _options;
    private readonly ILogger<OllamaCompletionService> _logger;
    private readonly SemaphoreSlim _concurrency;

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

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
            using var response = await _http.PostAsJsonAsync(ChatUrl, request, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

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
                "Ollama unavailable (model={Model}, base={BaseUrl}) — graceful degrade to empty completion.",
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
                    // Surface a real message so the chat does not show "(no response)".
                    yield return new AiStreamChunk(
                        TextDelta: $"The local AI model ({_options.Model}) failed or timed out: {moveError.Message}. " +
                                  "Check that Ollama is running (ollama serve) and the model is pulled. No action was taken.");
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
        response.EnsureSuccessStatusCode();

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
                            RequestedToolArgumentsJson: toolCallBuffer.ToString(),
                            ToolUseId: Guid.NewGuid().ToString("N")),
                        IsDone: true);
                }
                else
                {
                    // Model finished with neither text nor tool — common with small models + large tool lists.
                    if (!sawAnyContent)
                    {
                        _logger.LogWarning(
                            "Ollama returned empty completion (model={Model}, tools={ToolCount}, history={HistoryCount}).",
                            _options.Model, availableTools.Count, history.Count);
                        yield return new AiStreamChunk(
                            TextDelta: "The model returned an empty reply (no text and no tool call). " +
                                      "Try a single message that includes contact email, source, and description, " +
                                      "or start a new chat. If this keeps happening, the tool list may be too large for this model.");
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
                    RequestedToolArgumentsJson: toolCallBuffer.ToString(),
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

        // qwen3.5* can return empty content when thinking fills the window — force think off.
        return new OllamaChatRequest(
            _options.Model,
            BuildMessages(history),
            availableTools.Count > 0 ? BuildTools(availableTools) : null,
            stream,
            options,
            Think: false);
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
            var argsJson = JsonSerializer.Serialize(toolCall.Function.Arguments);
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
