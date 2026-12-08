using IESEnterprise.Platform.AiFramework.Services.Ai;
using Xunit;

namespace IESEnterprise.Architecture.Tests;

/// <summary>
/// P7-01: autonomy must default off so background AI cannot run until a tenant opts in.
/// </summary>
public sealed class AutonomyDefaultsArchitectureTests
{
    [Fact]
    public void TenantAiSettings_AutonomyEnabled_defaults_to_false()
    {
        var settings = new TenantAiSettings(AiEnabled: true, PreferredProvider: null);

        Assert.False(settings.AutonomyEnabled);
        Assert.Empty(settings.AllowedAutonomyActions);
        Assert.False(settings.AllowsAutonomy(AiAutonomyActions.RecomputeLeadFitScore));
        Assert.False(settings.AllowsAutonomy(AiAutonomyActions.RecomputeOpportunityHealth));
    }

    [Fact]
    public void TenantAiSettings_AllowsAutonomy_requires_master_and_opt_in_and_allow_list()
    {
        var off = new TenantAiSettings(
            AiEnabled: true,
            PreferredProvider: null,
            AutonomyEnabled: false,
            AutonomyAllowedActions: [AiAutonomyActions.RecomputeLeadFitScore]);

        Assert.False(off.AllowsAutonomy(AiAutonomyActions.RecomputeLeadFitScore));

        var on = new TenantAiSettings(
            AiEnabled: true,
            PreferredProvider: null,
            AutonomyEnabled: true,
            AutonomyAllowedActions: [AiAutonomyActions.RecomputeOpportunityHealth]);

        Assert.True(on.AllowsAutonomy(AiAutonomyActions.RecomputeOpportunityHealth));
        Assert.False(on.AllowsAutonomy(AiAutonomyActions.RecomputeLeadFitScore));
    }

    [Fact]
    public void AiAutonomyDebounce_coalesces_within_window()
    {
        AiAutonomyDebounce.ResetForTests();
        var key = "test-debounce-key-" + Guid.NewGuid().ToString("N");

        Assert.True(AiAutonomyDebounce.TryAcquire(key, TimeSpan.FromMinutes(5)));
        Assert.False(AiAutonomyDebounce.TryAcquire(key, TimeSpan.FromMinutes(5)));
    }
}
