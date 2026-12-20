using IESEnterprise.SalesManagement.Application.Services;
using Xunit;

namespace IESEnterprise.SalesManagement.Tests;

public sealed class PipelineReconcileProbabilityTests
{
    [Theory]
    [InlineData("Prospecting", 5)]
    [InlineData("Qualification", 15)]
    [InlineData("Proposal", 40)]
    [InlineData("Negotiation", 70)]
    [InlineData("ClosedWon", 100)]
    public void Default_probability_for_stage(string stage, decimal expected)
    {
        Assert.Equal(expected, PipelineReconcileService.DefaultProbabilityForStage(stage));
    }
}
