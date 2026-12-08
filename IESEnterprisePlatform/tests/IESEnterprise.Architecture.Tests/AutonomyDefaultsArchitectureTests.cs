using System.Reflection;
using System.Text.RegularExpressions;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using Xunit;

namespace IESEnterprise.Architecture.Tests;

/// <summary>
/// P7-01 / P7-05: autonomy must default off; allow-list must never admit CRM/Sales write tools.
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

    /// <summary>
    /// P7-05: autonomous actions are recompute/suggest only — never a catalog write tool name.
    /// </summary>
    [Fact]
    public void Autonomy_allow_list_must_not_contain_any_write_tool_name()
    {
        var writeTools = McpToolCatalog.WriteToolNames;
        var overlaps = AiAutonomyActions.Known
            .Where(a => writeTools.Contains(a))
            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Assert.True(overlaps.Count == 0,
            "AiAutonomyActions.Known must not include write tools. Overlaps: " + string.Join(", ", overlaps));

        // Also reject common write-tool prefixes if someone adds a bad key later.
        var badPrefix = AiAutonomyActions.Known
            .Where(a =>
                a.StartsWith("crm_", StringComparison.OrdinalIgnoreCase) ||
                a.StartsWith("sales_", StringComparison.OrdinalIgnoreCase) ||
                a.StartsWith("campaign_", StringComparison.OrdinalIgnoreCase) ||
                a.StartsWith("activity_", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.True(badPrefix.Count == 0,
            "Autonomy actions must not look like agent write tools: " + string.Join(", ", badPrefix));

        // Positive shape: recompute.* / enrich.* only (v1 policy).
        foreach (var action in AiAutonomyActions.Known)
        {
            Assert.True(
                action.StartsWith("recompute.", StringComparison.Ordinal) ||
                action.StartsWith("enrich.", StringComparison.Ordinal),
                $"Unexpected autonomy action shape: {action}");
        }
    }

    /// <summary>
    /// P7-05: migration must default AutonomyEnabled to false (source-scanned under repo relative to test bin).
    /// </summary>
    [Fact]
    public void Migration_AddTenantAutonomyConfig_defaults_AutonomyEnabled_to_false()
    {
        var migrationPath = FindRepoFile(
            "src/Platform/IESEnterprise.Platform.Provisioning/Infrastructure/Persistence/Migrations/20261208180000_AddTenantAutonomyConfig.cs");

        Assert.True(migrationPath is not null,
            "Missing migration 20261208180000_AddTenantAutonomyConfig.cs — AutonomyEnabled must ship with defaultValue: false.");

        var text = File.ReadAllText(migrationPath!);

        Assert.Contains("AutonomyEnabled", text, StringComparison.Ordinal);
        Assert.Matches(
            new Regex(
                @"name:\s*""AutonomyEnabled""[\s\S]*?defaultValue:\s*false",
                RegexOptions.Multiline),
            text);

        // Guard against accidental true default.
        Assert.DoesNotMatch(
            new Regex(
                @"name:\s*""AutonomyEnabled""[\s\S]*?defaultValue:\s*true",
                RegexOptions.Multiline),
            text);
    }

    private static string? FindRepoFile(string relativeUnderPlatform)
    {
        // Test bin is typically .../tests/IESEnterprise.Architecture.Tests/bin/Debug/net10.0/
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "IESEnterprisePlatform", relativeUnderPlatform);
            if (File.Exists(candidate)) return candidate;

            // When cwd is already IESEnterprisePlatform
            candidate = Path.Combine(dir.FullName, relativeUnderPlatform);
            if (File.Exists(candidate)) return candidate;
        }

        return null;
    }
}
