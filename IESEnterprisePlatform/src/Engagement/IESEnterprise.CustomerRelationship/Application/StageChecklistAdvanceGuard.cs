using IESEnterprise.CustomerRelationship.Domain.Exceptions;

namespace IESEnterprise.CustomerRelationship.Application;

public sealed class StageChecklistOptions
{
    public const string SectionName = "Crm:StageChecklist";
    public bool EnforceOnAdvance { get; set; } = false;
}

/// <summary>SLS-20 — optional gate before AdvanceStage when product requires checklist completion.</summary>
public static class StageChecklistAdvanceGuard
{
    public static void EnsureReadyToLeaveStage(
        string currentStage,
        IReadOnlyDictionary<string, bool> completionByCode,
        bool enforce)
    {
        if (!enforce) return;

        var missing = StageActivityChecklist.RequiredForAdvance(currentStage)
            .Where(i => !completionByCode.TryGetValue(i.Code, out var done) || !done)
            .Select(i => i.Label)
            .ToList();

        if (missing.Count > 0)
            throw new CrmDomainException(
                $"Complete required stage checklist before advancing: {string.Join("; ", missing)}");
    }
}
