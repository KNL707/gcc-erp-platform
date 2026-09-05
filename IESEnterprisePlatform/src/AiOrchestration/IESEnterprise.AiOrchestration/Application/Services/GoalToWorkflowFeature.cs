using IESEnterprise.Platform.AiFramework.Services.Ai;
using System.Text.Json;

namespace IESEnterprise.AiOrchestration.Application.Services;

public sealed record GoalToWorkflowInput(string Goal, IReadOnlyList<AiToolDefinition> AllowedTools);
public sealed record ProposedWorkflowStep(int SequenceOrder, string ToolName, string ArgsJson, string Rationale);
public sealed record ProposedWorkflowSteps(IReadOnlyList<ProposedWorkflowStep> Steps);

public sealed class GoalToWorkflowFeature(AiProviderFallbackChain fallbackChain)
    : AbstractAiFeature<GoalToWorkflowInput, ProposedWorkflowSteps>(fallbackChain)
{
    public override string FeatureKey => "ai_orchestration.goal_to_workflow";

    protected override IReadOnlyList<AiChatMessage> BuildMessages(GoalToWorkflowInput input, AiFeatureContext ctx)
    {
        var catalog = string.Join("\n", input.AllowedTools.Select(t =>
            $"- {t.Name}: {t.Description}\n  schema: {t.JsonInputSchema}"));

        var system = $$"""
            You are a workflow-planning assistant for a GCC-market ERP platform. Given a
            user's natural-language goal, propose an ORDERED sequence of tool calls that
            accomplishes it, using ONLY the tools listed below — never invent a tool name;
            a tool not in this list is not available to this user.

            Available tools:
            {{catalog}}

            Respond with STRICT JSON only, no prose, no markdown fences:
            {"steps": [{"toolName": "...", "argsJson": "...", "rationale": "..."}]}
            argsJson must be a JSON-encoded STRING matching the named tool's own schema.
            If the goal cannot be accomplished with the available tools, return {"steps": []}.
            """;

        return [new AiChatMessage("system", system), new AiChatMessage("user", input.Goal)];
    }

    protected override (ProposedWorkflowSteps Value, decimal Confidence) ParseResult(
        AiCompletionResult completion, GoalToWorkflowInput input, AiFeatureContext ctx)
    {
        var text = (completion.TextResponse ?? string.Empty).Trim();
        if (text.StartsWith("```"))
        {
            var firstNewline = text.IndexOf('\n');
            var lastFence = text.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNewline > 0 && lastFence > firstNewline)
                text = text[(firstNewline + 1)..lastFence].Trim();
        }

        using var doc = JsonDocument.Parse(text);
        if (!doc.RootElement.TryGetProperty("steps", out var stepsEl) || stepsEl.ValueKind != JsonValueKind.Array)
            throw new FormatException($"Model response missing 'steps' array: {text}");

        var allowedNames = input.AllowedTools.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var steps = new List<ProposedWorkflowStep>();
        var order = 1;

        foreach (var s in stepsEl.EnumerateArray())
        {
            var toolName = s.TryGetProperty("toolName", out var tn) ? tn.GetString() : null;
            var argsJson = s.TryGetProperty("argsJson", out var aj) ? aj.GetString() : null;
            var rationale = s.TryGetProperty("rationale", out var r) ? r.GetString() : null;

            if (string.IsNullOrWhiteSpace(toolName) || string.IsNullOrWhiteSpace(rationale))
                continue; // malformed single step — skip it, don't fail the whole draft

            // Parse-time defense in depth. The handler re-checks this again
            // independently (AG3 constraint) — a prompt/parse filter alone
            // is never a security boundary.
            if (!allowedNames.Contains(toolName))
                continue;

            steps.Add(new ProposedWorkflowStep(order++, toolName, argsJson ?? "{}", rationale.Trim()));
        }

        return (new ProposedWorkflowSteps(steps), steps.Count > 0 ? 0.7m : 0m);
    }
}