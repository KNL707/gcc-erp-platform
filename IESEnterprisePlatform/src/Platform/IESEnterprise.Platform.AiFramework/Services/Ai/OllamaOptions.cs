namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P2-10: Configurable Ollama operations. Bound from configuration section <c>Ai:Ollama</c>
/// (legacy keys <c>Ai:OllamaModel</c> / <c>Ai:OllamaBaseUrl</c> still work via fallbacks in the service).
/// </summary>
public sealed class OllamaOptions
{
    public const string SectionName = "Ai:Ollama";

    public string Model { get; set; } = "qwen3.5:9b";
    public string BaseUrl { get; set; } = "http://localhost:11434";

    /// <summary>Context window size (num_ctx) when the runtime supports it.</summary>
    public int NumCtx { get; set; } = 8192;

    /// <summary>HTTP timeout in seconds for Ollama completion calls.</summary>
    public int TimeoutSeconds { get; set; } = 120;

    /// <summary>Max concurrent Ollama requests process-wide (0 = unlimited).</summary>
    public int MaxConcurrentRequests { get; set; } = 4;

    /// <summary>
    /// When true, transport failures return a deterministic message instead of throwing.
    /// </summary>
    public bool GracefulDegradeWhenUnavailable { get; set; } = true;

    /// <summary>
    /// When true, send <c>think: false</c> on /api/chat. Default <c>false</c> (omit the field):
    /// several Ollama builds return HTTP 400 when <c>think</c> is present, especially with tools.
    /// </summary>
    public bool SendThink { get; set; } = false;
}
