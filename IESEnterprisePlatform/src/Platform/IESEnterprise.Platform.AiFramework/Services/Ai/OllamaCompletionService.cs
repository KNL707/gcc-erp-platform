using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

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

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public OllamaCompletionService(
        IHttpClientFactory factory,
        IOptions<OllamaOptions> options,
        ILogger<OllamaCompletionService> logger)
    {
        _options = options.Value;
        _logger = logger;
        _http = factory.CreateClient("ollama");

        // Align client timeout with options (HttpClient.Timeout is per-instance).
        var timeoutSeconds = Math.Clamp(_options.TimeoutSeconds, 10, 600);
        _http.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        var max = _options.MaxConcurrentRequests;
        _concurrency = max > 0
            ? new SemaphoreSlim(max, max)
            : new SemaphoreSlim(int.MaxValue, int.MaxValue);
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
            return new AiCompletionResult(TextResponse: string.Empty, RequestedToolName: null, RequestedToolArgumentsJson: null, ToolUseId: null);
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
            await foreach (var chunk in StreamCoreAsync(history, availableTools, ct).ConfigureAwait(false))
                yield return chunk;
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
        OllamaChatRequest request;
        try
        {
            request = BuildRequest(history, availableTools, stream: true);
        }
        catch (Exception ex) when (_options.GracefulDegradeWhenUnavailable)
        {
            _logger.LogWarning(ex, "Ollama stream setup failed — graceful degrade.");
            yield return new AiStreamChunk(IsDone: true);
            yield break;
        }

        HttpResponseMessage? response = null;
        StreamReader? reader = null;
        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, ChatUrl)
            {
                Content = JsonContent.Create(request, options: JsonOpts)
            };

            response = await _http.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            reader = new StreamReader(stream, Encoding.UTF8);

            var toolCallBuffer = new StringBuilder();
            var hasToolCall = false;
            string? pendingToolName = null;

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
                    yield return new AiStreamChunk(TextDelta: chunk.Message.Content);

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
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (_options.GracefulDegradeWhenUnavailable)
        {
            _logger.LogWarning(ex,
                "Ollama stream failed (model={Model}) — graceful degrade.", _options.Model);
            yield return new AiStreamChunk(IsDone: true);
        }
        finally
        {
            reader?.Dispose();
            response?.Dispose();
        }
    }

    private string ChatUrl
    {
        get
        {
            var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
                ? "http://localhost:11434"
                : _options.BaseUrl.TrimEnd('/');
            return $"{baseUrl}/api/chat";
        }
    }

    private OllamaChatRequest BuildRequest(
        IReadOnlyList<AiChatMessage> history,
        IReadOnlyList<AiToolDefinition> availableTools,
        bool stream)
    {
        var model = string.IsNullOrWhiteSpace(_options.Model) ? "qwen3.5:9b" : _options.Model;
        var options = new Dictionary<string, object>
        {
            ["num_ctx"] = Math.Clamp(_options.NumCtx, 512, 131072)
        };

        return new OllamaChatRequest(
            model,
            BuildMessages(history),
            availableTools.Count > 0 ? BuildTools(availableTools) : null,
            stream,
            options);
    }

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

    public void Dispose() => _concurrency.Dispose();

    private sealed record OllamaChatRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] List<OllamaMessage> Messages,
        [property: JsonPropertyName("tools")] List<OllamaToolSpec>? Tools,
        [property: JsonPropertyName("stream")] bool Stream,
        [property: JsonPropertyName("options")] Dictionary<string, object>? Options);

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
        [property: JsonPropertyName("done")] bool Done);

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
