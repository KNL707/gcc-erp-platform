using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;


namespace IESEnterprise.Platform.AiFramework.Services.Ai;

public sealed class ClaudeCompletionService : IAiCompletionService
{
    private readonly HttpClient _http;
    private readonly string _model;

    public ClaudeCompletionService(IHttpClientFactory factory, IConfiguration config)
    {
        _http = factory.CreateClient("anthropic");
        _http.BaseAddress ??= new Uri("https://api.anthropic.com/v1/");
        var apiKey = config["Ai:AnthropicApiKey"]
            ?? throw new InvalidOperationException(
                "Ai:AnthropicApiKey not configured — set via user-secrets, never appsettings.json.");
        _http.DefaultRequestHeaders.Add("x-api-key", apiKey);
        _http.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
        _model = config["Ai:Model"] ?? "claude-sonnet-5";
    }

    public IAsyncEnumerable<AiStreamChunk> StreamAsync(
        IReadOnlyList<AiChatMessage> history, IReadOnlyList<AiToolDefinition> availableTools, CancellationToken ct = default)
    {
        throw new NotImplementedException("Claude streaming not yet implemented.");
    }

    public async Task<AiCompletionResult> CompleteAsync(
        IReadOnlyList<AiChatMessage> history, IReadOnlyList<AiToolDefinition> availableTools, CancellationToken ct = default)
    {
        var body = new JsonObject
        {
            ["model"] = _model,
            ["max_tokens"] = 1024,
            ["messages"] = new JsonArray(history.Select(m => (JsonNode)new JsonObject
            {
                ["role"] = m.Role,
                ["content"] = m.Content
            }).ToArray()),
            ["tools"] = new JsonArray(availableTools.Select(t => (JsonNode)new JsonObject
            {
                ["name"] = t.Name,
                ["description"] = t.Description,
                ["input_schema"] = JsonNode.Parse(t.JsonInputSchema)
            }).ToArray())
        };

        using var response = await _http.PostAsJsonAsync("messages", body, ct);
        response.EnsureSuccessStatusCode();

        var doc = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: ct)
            ?? throw new InvalidOperationException("Empty response from Claude API.");

        string? text = null;
        string? toolName = null;
        string? toolArgsJson = null;
        string? toolUseId = null;

        foreach (var block in doc.RootElement.GetProperty("content").EnumerateArray())
        {
            var type = block.GetProperty("type").GetString();
            if (type == "text")
                text = (text ?? "") + block.GetProperty("text").GetString();
            else if (type == "tool_use")
            {
                toolName = block.GetProperty("name").GetString();
                toolArgsJson = block.GetProperty("input").GetRawText();
                toolUseId = block.GetProperty("id").GetString();
                break; // one tool call per turn — orchestrator loops for multi-step
            }
        }

        int? inputTokens = null, outputTokens = null;
        if (doc.RootElement.TryGetProperty("usage", out var usage))
        {
            if (usage.TryGetProperty("input_tokens", out var i) && i.TryGetInt32(out var iv)) inputTokens = iv;
            if (usage.TryGetProperty("output_tokens", out var o) && o.TryGetInt32(out var ov)) outputTokens = ov;
        }

        return new AiCompletionResult(text, toolName, toolArgsJson, toolUseId, inputTokens, outputTokens);
    }
}