namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// Carries token counts from the successful provider result into <see cref="IAiCallAuditSink.RecordAsync"/>
/// without breaking existing sink signatures. Set by <see cref="AiProviderFallbackChain"/>; read by
/// <see cref="CompositeAiCallAuditSink"/>.
/// </summary>
public static class AiCallTokenContext
{
    private static readonly AsyncLocal<AiTokenUsage?> CurrentValue = new();

    public static AiTokenUsage? Current
    {
        get => CurrentValue.Value;
        set => CurrentValue.Value = value;
    }
}
