namespace IESEnterprise.CustomerRelationship.Application;

/// <summary>
/// SLS-20 — static stage → Activity Advisor checklist (mirrors StageDocumentRequirements).
/// </summary>
public sealed record StageChecklistItemDefinition(
    string Code,
    string Label,
    bool RequiredForAdvance);

public static class StageActivityChecklist
{
    private static readonly Dictionary<string, IReadOnlyList<StageChecklistItemDefinition>> ByStage =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Prospecting"] =
            [
                new("discover_need", "Confirm business need / pain", RequiredForAdvance: false),
                new("identify_sponsor", "Identify economic sponsor", RequiredForAdvance: false),
            ],
            ["Qualification"] =
            [
                new("budget_confirmed", "Budget range confirmed", RequiredForAdvance: true),
                new("decision_process", "Decision process mapped", RequiredForAdvance: false),
                new("timeline_agreed", "Purchase timeline agreed", RequiredForAdvance: false),
            ],
            ["Proposal"] =
            [
                new("solution_scoped", "Solution scope agreed with buyer", RequiredForAdvance: true),
                new("proposal_sent", "Formal proposal delivered", RequiredForAdvance: true),
                new("stakeholders_briefed", "Key stakeholders briefed", RequiredForAdvance: false),
            ],
            ["Negotiation"] =
            [
                new("commercial_terms", "Commercial terms under discussion", RequiredForAdvance: true),
                new("legal_review", "Legal / procurement engaged if required", RequiredForAdvance: false),
                new("close_plan", "Close plan with next step date", RequiredForAdvance: true),
            ],
        };

    public static IReadOnlyList<StageChecklistItemDefinition> ForStage(string stage) =>
        ByStage.TryGetValue(stage, out var items) ? items : Array.Empty<StageChecklistItemDefinition>();

    public static IReadOnlyList<StageChecklistItemDefinition> RequiredForAdvance(string stage) =>
        ForStage(stage).Where(i => i.RequiredForAdvance).ToList();
}
