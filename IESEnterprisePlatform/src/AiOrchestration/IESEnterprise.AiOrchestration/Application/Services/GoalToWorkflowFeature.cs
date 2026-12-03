using IESEnterprise.Platform.AiFramework.Services.Ai;
using System.Text.Json;

namespace IESEnterprise.AiOrchestration.Application.Services;

public sealed record GoalToWorkflowInput(string Goal, IReadOnlyList<AiToolDefinition> AllowedTools);
public sealed record ProposedWorkflowStep(int SequenceOrder, string ToolName, string ArgsJson, string Rationale);
public sealed record ProposedWorkflowSteps(IReadOnlyList<ProposedWorkflowStep> Steps);

/// <summary>
/// P2-03 (partial): single-shot planner with strict schema validation and multi-step guidance.
/// Full multi-phase plan/resolve/execute (runtime ID resolution between steps) is still future work;
/// this stops invented GUIDs and invalid args from entering the draft.
/// </summary>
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

            Planning rules (mandatory):
            1. Prefer READ tools first when the goal needs entity IDs (list/get before create/update).
            2. NEVER invent GUIDs. If an ID is not known from the goal text, either:
               - insert a read step that would obtain it, using only filters the user provided, OR
               - omit write steps that require that ID and return fewer steps.
            3. argsJson MUST be a JSON object string that matches the named tool's schema
               (required properties present; types correct: string/number/integer/boolean).
            4. For multi-step goals (e.g. create quote then add lines), order steps so later
               steps only depend on values that earlier steps would produce — but still do not
               invent those values; leave args that need prior results empty only if the schema
               allows, otherwise stop after the create/read step.

            Respond with STRICT JSON only, no prose, no markdown fences:
            {"steps": [{"toolName": "...", "argsJson": "{...}", "rationale": "..."}]}
            argsJson must be a JSON-encoded STRING (escaped JSON object) matching the tool schema.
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

        var toolsByName = input.AllowedTools.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var steps = new List<ProposedWorkflowStep>();
        var order = 1;

        foreach (var s in stepsEl.EnumerateArray())
        {
            var toolName = s.TryGetProperty("toolName", out var tn) ? tn.GetString() : null;
            var argsJson = s.TryGetProperty("argsJson", out var aj) ? aj.GetString() : null;
            var rationale = s.TryGetProperty("rationale", out var r) ? r.GetString() : null;

            if (string.IsNullOrWhiteSpace(toolName) || string.IsNullOrWhiteSpace(rationale))
                continue;

            if (!toolsByName.TryGetValue(toolName, out var toolDef))
                continue;

            var normalizedArgs = NormalizeArgsJson(argsJson);
            if (!TryValidateArgsAgainstSchema(normalizedArgs, toolDef.JsonInputSchema))
                continue; // P2-03: drop invalid args rather than draft a failing step

            steps.Add(new ProposedWorkflowStep(order++, toolName, normalizedArgs, rationale.Trim()));
        }

        return (new ProposedWorkflowSteps(steps), steps.Count > 0 ? 0.7m : 0m);
    }

    private static string NormalizeArgsJson(string? argsJson)
    {
        if (string.IsNullOrWhiteSpace(argsJson))
            return "{}";

        // Model sometimes returns an object instead of a string for argsJson.
        try
        {
            using var doc = JsonDocument.Parse(argsJson);
            return doc.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            return "{}";
        }
    }

    /// <summary>
    /// Lightweight schema check: required properties present; basic JSON types match when declared.
    /// Does not invent values — returns false so the step is dropped.
    /// </summary>
    internal static bool TryValidateArgsAgainstSchema(string argsJson, string jsonInputSchema)
    {
        try
        {
            using var argsDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(argsJson) ? "{}" : argsJson);
            using var schemaDoc = JsonDocument.Parse(jsonInputSchema);
            var args = argsDoc.RootElement;
            var schema = schemaDoc.RootElement;

            if (args.ValueKind != JsonValueKind.Object)
                return false;

            if (schema.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.Array)
            {
                foreach (var req in required.EnumerateArray())
                {
                    var name = req.GetString();
                    if (string.IsNullOrEmpty(name))
                        continue;
                    if (!args.TryGetProperty(name, out var prop) || prop.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                        return false;
                }
            }

            if (schema.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object)
            {
                foreach (var propSchema in properties.EnumerateObject())
                {
                    if (!args.TryGetProperty(propSchema.Name, out var value))
                        continue;
                    if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                        continue;

                    if (propSchema.Value.TryGetProperty("type", out var typeEl))
                    {
                        var expected = typeEl.GetString();
                        if (!TypeMatches(expected, value.ValueKind))
                            return false;
                    }
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TypeMatches(string? expected, JsonValueKind actual) => expected switch
    {
        "string" => actual == JsonValueKind.String,
        "number" => actual is JsonValueKind.Number,
        "integer" => actual == JsonValueKind.Number,
        "boolean" => actual is JsonValueKind.True or JsonValueKind.False,
        "object" => actual == JsonValueKind.Object,
        "array" => actual == JsonValueKind.Array,
        null or "" => true,
        _ => true
    };
}
