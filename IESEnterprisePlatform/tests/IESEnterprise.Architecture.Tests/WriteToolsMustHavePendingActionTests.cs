using System.Text.RegularExpressions;
using FluentAssertions;

namespace IESEnterprise.Architecture.Tests;

/// <summary>
/// P5-02 — every isWrite: true tool in AiToolRegistry must either:
///   1. declare buildPendingAction: (chat confirmation dialog), or
///   2. appear in AllowedWithoutPendingAction with a reviewed reason.
/// Prevents new write tools from shipping silent (no human confirm).
/// </summary>
public sealed class WriteToolsMustHavePendingActionTests
{
    private const string RegistryPath =
        "src/Presentation/IESEnterprise.Web/Services/AI/AiToolRegistry.cs";

    /// <summary>
    /// Tools that may omit buildPendingAction — each entry needs a short reason.
    /// crm_upload_opportunity_attachment was removed after P5-04 (now has pending action).
    /// </summary>
    private static readonly Dictionary<string, string> AllowedWithoutPendingAction = new(StringComparer.Ordinal)
    {
        ["sales_create_quote"] = "Phase 6 Quote Assistant will add confirmation diffs.",
        ["sales_add_quote_line"] = "Phase 6 Quote Assistant will add confirmation diffs.",
        ["sales_set_quote_price_book"] = "Phase 6 Quote Assistant will add confirmation diffs.",

        ["activity_create_task"] = "Activity pending-action polish deferred.",
        ["activity_log_call"] = "Activity pending-action polish deferred.",
        ["activity_schedule_call"] = "Activity pending-action polish deferred.",
        ["activity_log_meeting"] = "Activity pending-action polish deferred.",
        ["activity_create_note"] = "Activity pending-action polish deferred.",
    };

    [Fact]
    public void Every_write_tool_has_buildPendingAction_or_allowlist_reason()
    {
        var src = File.ReadAllText(Path.Combine(RepoRoot(), RegistryPath.Replace('/', Path.DirectorySeparatorChar)));

        var writeTools = ParseWriteTools(src);
        writeTools.Should().NotBeEmpty("AiToolRegistry must declare isWrite: true tools");

        var problems = new List<string>();

        foreach (var (name, hasPending) in writeTools.OrderBy(kv => kv.Key))
        {
            var allowed = AllowedWithoutPendingAction.ContainsKey(name);
            if (!hasPending && !allowed)
                problems.Add(name + ": isWrite true but no buildPendingAction: (add one or allow-list with reason)");
            if (hasPending && allowed)
                problems.Add(name + ": has buildPendingAction — remove stale AllowedWithoutPendingAction entry");
        }

        foreach (var key in AllowedWithoutPendingAction.Keys.Where(k => !writeTools.ContainsKey(k)).Order())
            problems.Add("AllowedWithoutPendingAction entry '" + key + "' is stale (tool not found as isWrite in registry)");

        problems.Should().BeEmpty(
            problems.Count == 0
                ? ""
                : "P5-02 write-tool confirmation drift:\n  - " + string.Join("\n  - ", problems));
    }

    [Fact]
    public void Phase5_crm_core_writes_must_not_be_on_the_allowlist()
    {
        string[] required =
        [
            "crm_convert_lead",
            "crm_set_lead_qualification",
            "crm_advance_opportunity_stage",
            "crm_create_lead",
        ];

        foreach (var name in required)
            AllowedWithoutPendingAction.Should().NotContainKey(name,
                name + " is a Phase 5 assisted-write tool and must not be exempt from confirmation");
    }

    private static Dictionary<string, bool> ParseWriteToolNames(string source)
    {
        // Register("name", ..., isWrite: true|false, ...)
        var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var rx = new Regex(
            @"Register\(\s*\""(?<name>[^\""]+)\""[^;]*?isWrite:\s*(?<w>true|false)",
            RegexOptions.Singleline);
        foreach (Match m in rx.Matches(source))
            result[m.Groups["name"].Value] = m.Groups["w"].Value == "true";
        return result.Where(kv => kv.Value).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> ParseToolsWithPendingAction(string source)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // crude: Register("name" ... buildPendingAction:
        var rx = new Regex(
            @"Register\(\s*\""(?<name>[^\""]+)\""[\s\S]*?buildPendingAction\s*:",
            RegexOptions.Multiline);
        foreach (Match m in rx.Matches(source))
            set.Add(m.Groups["name"].Value);
        return set;
    }
}
