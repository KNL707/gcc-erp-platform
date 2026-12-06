using System.Text.Json;

namespace IESEnterprise.CustomerRelationship.Application.Services.Ai;

/// <summary>
/// P4-04b: what is stored in <c>AiFieldValue</c> (EntityType "Opportunity", FieldKey "health_narration").
/// The score and reason codes are kept so a stored narration is only reused while the deterministic result it
/// explains is unchanged - otherwise the words could describe a score the opportunity no longer has.
/// </summary>
public sealed record StoredOpportunityHealthNarration(
    int Score, string Band, IReadOnlyList<string> FactorCodes, string Summary, string SuggestedFocus)
{
    public const string FieldKey = "health_narration";
    public const string EntityType = "Opportunity";

    public static StoredOpportunityHealthNarration From(OpportunityHealthResult result, OpportunityHealthNarration narration) =>
        new(narration.Score, narration.Band.ToString(),
            result.Factors.Select(f => f.Code).OrderBy(c => c, StringComparer.Ordinal).ToList(),
            narration.Summary, narration.SuggestedFocus);

    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>Null for anything unreadable - a bad cache entry must never break the request, it just gets regenerated.</summary>
    public static StoredOpportunityHealthNarration? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var v = JsonSerializer.Deserialize<StoredOpportunityHealthNarration>(json);
            return v is { FactorCodes: not null, Summary: not null, SuggestedFocus: not null, Band: not null } ? v : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>True while the stored words still describe the CURRENT deterministic result.</summary>
    public bool Matches(OpportunityHealthResult current) =>
        current.Score == Score &&
        FactorCodes.OrderBy(c => c, StringComparer.Ordinal)
            .SequenceEqual(current.Factors.Select(f => f.Code).OrderBy(c => c, StringComparer.Ordinal));
}
