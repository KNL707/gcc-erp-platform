namespace IESEnterprise.Web.Services.Ai;

/// <summary>
/// Scoped (per-circuit) bridge letting any descendant component request the
/// GLOBAL assistant panel (MainLayout, W2) open with a specific priming
/// message — for screens with no per-screen panel of their own (e.g. a
/// grid row action). Same lifetime/registration pattern as
/// BearerTokenAccessor/ActiveBusinessUnitAccessor: a plain state/event
/// holder, not a component, alive for the circuit's whole lifetime.
///
/// Does NOT know what "ask about Lead X" means — the caller composes the
/// full priming text itself (same "host knows, shared infra doesn't"
/// principle as every other AiAssistSlidePanel callback).
/// </summary>
public sealed class GlobalAssistantBridge
{
    public event Action<string>? OpenRequested;

    public void RequestOpen(string primingText) => OpenRequested?.Invoke(primingText);
}