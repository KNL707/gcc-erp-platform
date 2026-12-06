using System.Text.RegularExpressions;
using FluentAssertions;

namespace IESEnterprise.Architecture.Tests;

/// <summary>
/// P5-02: every write tool in AiToolRegistry must either:
///   1. supply buildPendingAction, or
///   2. appear in AllowedWithoutPendingAction with a reviewed reason.
/// </summary>
public class WriteToolsMustHavePendingActionTests
{
    private static readonly string RegistryPath = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..",
        "src", "Presentation", "IESEnterprise.Web", "Services", "AI", "AiToolRegistry.cs"));

    /// <summary>
    /// Tools that may omit buildPendingAction — each entry needs a short reason.
    /// crm_upload_opportunity_attachment was removed after P5-04 (now has pending action).
    /// </summary>
    private static readonly Dictionary<string, string> AllowedWithoutPendingAction = new(StringComparer.Ordinal)
    {
        ["sales_create_quote"] = "Phase 6 Quote Assistant will add confirmation diffs.",
        ["sales_add_quote_line"] = "Phase 6 Quote Assistant will add confirmation diffs.",
        ["sales_set_quote_price_book"] = "Phase 6 Quote Assistant will add confirmation diffs.",
        ["campaign_create_email_template"] = "Campaign write confirm UX deferred.",
        ["campaign_archive_email_template"] = "Campaign write confirm UX deferred.",
        ["campaign_unarchive_email_template"] = "Campaign write confirm UX deferred.",
        ["activity_create_task"] = "Activity pending-action polish deferred.",
        ["activity_log_call"] = "Activity pending-action polish deferred.",
        ["activity_schedule_call"] = "Activity pending-action polish deferred.",
        ["activity_log_meeting"] = "Activity pending-action polish deferred.",
        ["activity_create_note"] = "Activity pending-action polish deferred.",
    };

    [Fact]
    public void Write_tools_must_have_buildPendingAction_or_allow_list_reason()
    {
        var source = File.ReadAllText(RegistryPath);
        var writeTools = ParseWriteToolNames(source);
        var withPending = ParseToolsWithPendingAction(source);

        var problems = new List<string>();
        foreach (var name in writeTools.Keys.Order())
        {
            var allowed = AllowedWithoutPendingAction.ContainsKey(name);
            var hasPending = withPending.Contains(name);
            if (!hasPending && !allowed)
                problems.Add(name + ": isWrite tool missing buildPendingAction and not on AllowedWithoutPendingAction");
            if (hasPending && allowed)
                problems.Add(name + ": has buildPendingAction — remove stale AllowedWithoutPendingAction entry");
        }

        foreach (var key in AllowedWithoutPendingAction.Keys.Where(k => !writeTools.ContainsKey(k)).Order())
            problems.Add("AllowedWithoutPendingAction entry '" + key + "' is stale (tool not found as isWrite in registry)");

        problems.Should().BeEmpty(string.Join("\n", problems));
    }

    [Fact]
    public void Allowed_list_reasons_are_non_empty()
    {
        foreach (var (name, reason) in AllowedWithoutPendingAction)
            reason.Should().NotBeNullOrWhiteSpace(name);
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
