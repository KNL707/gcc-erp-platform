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

    /// <summary>
    /// Context window (num_ctx). Default 32768 so a full agent tool list (~40 tools) fits;
    /// 8192 overflows with tool schemas. Raise further in config if needed.
    /// </summary>
    public int NumCtx { get; set; } = 32768;

    /// <summary>HTTP timeout in seconds for Ollama completion calls.</summary>
    public int TimeoutSeconds { get; set; } = 180;

    /// <summary>Max concurrent Ollama requests process-wide (0 = unlimited).</summary>
    public int MaxConcurrentRequests { get; set; } = 4;

    /// <summary>
    /// When true, transport failures return a deterministic message instead of throwing.
    /// </summary>
    public bool GracefulDegradeWhenUnavailable { get; set; } = true;

    /// <summary>
    /// When true, send <c>think: false</c> on /api/chat. Default false (omit field).
    /// </summary>
    public bool SendThink { get; set; } = false;

    /// <summary>
    /// Max characters per tool description sent to Ollama (keeps prompt under context).
    /// </summary>
    public int MaxToolDescriptionChars { get; set; } = 180;
}
