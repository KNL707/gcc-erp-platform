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
    /// Temporary exemptions. Each entry needs a reason a reviewer can check.
    /// Upload exemption removed after P5-04 (fileReferenceId + buildPendingAction).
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

    private static Dictionary<string, bool> ParseWriteTools(string src)
    {
        var marks = Regex.Matches(src, @"\bRegister\(\s*\""(?<n>\w+)\""");
        var result = new Dictionary<string, bool>(StringComparer.Ordinal);

        for (var i = 0; i < marks.Count; i++)
        {
            var name = marks[i].Groups["n"].Value;
            var start = marks[i].Index;
            var end = i + 1 < marks.Count ? marks[i + 1].Index : src.Length;
            var block = src.Substring(start, end - start);

            var isWrite = Regex.IsMatch(block, @"isWrite:\s*true\b");
            if (!isWrite) continue;

            var hasPending = Regex.IsMatch(block, @"buildPendingAction\s*:");
            result[name] = hasPending;
        }

        return result;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "IESEnterprisePlatform.sln"))
                || File.Exists(Path.Combine(dir.FullName, "IESEnterprise.sln"))
                || Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate repo root from " + AppContext.BaseDirectory);
    }
}
