using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Platform.Tests;

/// <summary>P4-01: the agent report allow-list is default-deny and can't expose ops/security data.</summary>
public sealed class AgentReportPolicyTests
{
    private static IReadOnlyList<IReportDefinition> AllDefinitions() =>
        typeof(IESEnterprise.Reporting.Crm.CrmOpportunityPipelineDefinition).Assembly.GetTypes()
            .Where(t => typeof(IReportDefinition).IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false }
                        && t.GetConstructor(Type.EmptyTypes) is not null)
            .Select(t => (IReportDefinition)Activator.CreateInstance(t)!)
            .ToList();

    [Fact]
    public void Definitions_are_discovered() => Assert.True(AllDefinitions().Count >= 15);

    [Fact]
    public void Every_allowed_key_is_a_real_report()
    {
        var real = AllDefinitions().Select(d => d.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ghosts = AgentReportPolicy.AllowedKeys.Where(k => !real.Contains(k)).ToList();
        Assert.True(ghosts.Count == 0, "Allow-list names reports that do not exist: " + string.Join(", ", ghosts));
    }

    [Fact]
    public void Ops_and_security_reports_are_never_agent_readable()
    {
        var sensitive = AllDefinitions().Where(d =>
            d.Key.StartsWith("ops.", StringComparison.OrdinalIgnoreCase) ||
            d.Key.StartsWith("security.", StringComparison.OrdinalIgnoreCase)).ToList();

        Assert.NotEmpty(sensitive);
        Assert.All(sensitive, d => Assert.False(AgentReportPolicy.IsAgentReadable(d.Key), d.Key));
    }

    [Fact]
    public void Never_prefix_wins_even_if_a_key_is_added_to_the_allow_list()
    {
        Assert.False(AgentReportPolicy.IsAgentReadable("security.user-directory"));
        Assert.False(AgentReportPolicy.IsAgentReadable("OPS.audit-activity"));
        Assert.DoesNotContain(AgentReportPolicy.AllowedKeys,
            k => AgentReportPolicy.NeverPrefixes.Any(p => k.StartsWith(p, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Unclassified_reports_are_denied_by_default()
    {
        Assert.False(AgentReportPolicy.IsAgentReadable("crm.some-future-report"));
        Assert.False(AgentReportPolicy.IsAgentReadable(""));
        Assert.False(AgentReportPolicy.IsAgentReadable("   "));
    }

    [Fact]
    public void People_level_composite_reports_stay_denied() =>
        Assert.All(AllDefinitions().Where(d => d.Key.StartsWith("composite.", StringComparison.OrdinalIgnoreCase)),
            d => Assert.False(AgentReportPolicy.IsAgentReadable(d.Key), d.Key));

    [Theory]
    [InlineData("crm.opportunity-pipeline")]
    [InlineData("crm.stalled-leads")]
    [InlineData("CRM.Stalled-Leads")]
    public void Pipeline_reports_the_analyst_needs_are_allowed(string key) =>
        Assert.True(AgentReportPolicy.IsAgentReadable(key));

    [Fact]
    public void Ops_ai_agent_activity_is_never_agent_readable() =>
        Assert.False(AgentReportPolicy.IsAgentReadable("ops.ai-agent-activity"));
}
