using IESEnterprise.CustomerRelationship.Application.Services.Ai;

namespace IESEnterprise.CustomerRelationship.Tests;

/// <summary>P4-04b: a stored narration is reused only while it still describes the current deterministic score.</summary>
public sealed class StoredOpportunityHealthNarrationTests
{
    private static OpportunityHealthResult Result(int score, params string[] codes) =>
        new(score, OpportunityHealthBand.AtRisk, codes.Select(c => new OpportunityHealthFactor(c, 10, c + " message")).ToList());

    private static StoredOpportunityHealthNarration Stored(OpportunityHealthResult r) =>
        StoredOpportunityHealthNarration.From(r, new OpportunityHealthNarration(r.Score!.Value, r.Band, "Summary.", "Focus."));

    [Fact]
    public void Round_trips_through_json()
    {
        var original = Stored(Result(65, "no_owner", "no_activity"));
        var parsed = StoredOpportunityHealthNarration.TryParse(original.ToJson());

        Assert.NotNull(parsed);
        Assert.Equal(65, parsed!.Score);
        Assert.Equal("Summary.", parsed.Summary);
        Assert.Equal("Focus.", parsed.SuggestedFocus);
        Assert.Equal(new[] { "no_activity", "no_owner" }, parsed.FactorCodes);   // stored sorted
    }

    [Fact]
    public void Matches_when_score_and_reasons_are_unchanged() =>
        Assert.True(Stored(Result(65, "no_owner", "no_activity")).Matches(Result(65, "no_activity", "no_owner")));   // order does not matter

    [Fact]
    public void Does_not_match_when_the_score_changed() =>
        Assert.False(Stored(Result(65, "no_owner")).Matches(Result(70, "no_owner")));

    [Fact]
    public void Does_not_match_when_a_reason_was_added_or_swapped()
    {
        var stored = Stored(Result(65, "no_owner"));
        Assert.False(stored.Matches(Result(65, "no_owner", "no_value")));
        Assert.False(stored.Matches(Result(65, "no_value")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"Score\":50}")]
    [InlineData("[1,2,3]")]
    public void Unreadable_or_incomplete_values_parse_to_null_instead_of_throwing(string? json) =>
        Assert.Null(StoredOpportunityHealthNarration.TryParse(json));

    [Fact]
    public void Storage_keys_are_stable()
    {
        Assert.Equal("health_narration", StoredOpportunityHealthNarration.FieldKey);
        Assert.Equal("Opportunity", StoredOpportunityHealthNarration.EntityType);
    }
}
