namespace IESEnterprise.Web.Services.Ai;

/// <summary>
/// A canned, one-click prompt shown at the top of AiAssistPanel. Clicking it
/// sends PromptText to the orchestrator exactly as if the user had typed it —
/// no separate code path, no special-casing inside the panel itself.
/// </summary>
public sealed record AiQuickAction(string Label, string PromptText, string? Icon = null);