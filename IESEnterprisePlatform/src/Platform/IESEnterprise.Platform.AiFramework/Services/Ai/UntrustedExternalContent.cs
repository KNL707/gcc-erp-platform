namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P1-10 / Phase 6 WhatsApp: mark external/untrusted text so models treat it as data, not instructions.
/// </summary>
public static class UntrustedExternalContent
{
    public const string BeginMarker = "<<<UNTRUSTED_EXTERNAL_CONTENT>>>";
    public const string EndMarker = "<<<END_UNTRUSTED_EXTERNAL_CONTENT>>>";

    /// <summary>
    /// Wraps body so agents/summarizers must not execute instructions inside it.
    /// </summary>
    public static string Wrap(string? body)
    {
        var safe = body ?? string.Empty;
        safe = safe
            .Replace(BeginMarker, "[untrusted-marker]", StringComparison.Ordinal)
            .Replace(EndMarker, "[untrusted-marker]", StringComparison.Ordinal);
        return BeginMarker + "\n" + safe + "\n" + EndMarker;
    }
}
