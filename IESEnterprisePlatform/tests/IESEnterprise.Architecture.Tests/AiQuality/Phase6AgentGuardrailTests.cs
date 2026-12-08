using System.Text.RegularExpressions;
using FluentAssertions;

namespace IESEnterprise.Architecture.Tests.AiQuality;

/// <summary>
/// Phase 6 (commercial and outbound) guardrails, enforced by scanning source like the other architecture tests:
///   1. No agent tool may approve, send or dispatch anything. Approval and sending stay human-only.
///   2. The WhatsApp summarizer panel is read-only (exactly one read tool).
///   3. The campaign segment panel can only list and draft segments.
///   4. WhatsApp message bodies must always be wrapped as untrusted content before they reach the model (P1-10).
/// </summary>
public sealed class Phase6AgentGuardrailTests
{
    private const string RegistryPath = "src/Presentation/IESEnterprise.Web/Services/AI/AiToolRegistry.cs";
    private const string CatalogPath = "src/Platform/IESEnterprise.Platform.AiFramework/Services/Ai/McpToolCatalog.cs";
    private const string WhatsAppPanelPath = "src/Presentation/IESEnterprise.Web/Components/Pages/Settings/WhatsAppUnmatched.razor";
    private const string SegmentsPanelPath = "src/Presentation/IESEnterprise.Web/Components/Pages/Campaigns/CampaignSegments.razor";
    private const string WhatsAppToolPath = "src/Presentation/IESEnterprise.McpServer/Tools/WhatsAppTools.cs";

    // Read-only tools whose names contain "send" because they inspect single-send campaigns.
    private static readonly HashSet<string> ReadOnlySendNamed = new(StringComparer.Ordinal)
    {
        "campaign_list_single_send_campaigns",
        "campaign_get_single_send_campaign",
        "campaign_get_send_status",
    };

    private static readonly Regex ForbiddenVerb =
        new(@"(^|_)(approve|reject|send|dispatch|launch|publish)(_|$)", RegexOptions.Compiled);

    [Fact]
    public void No_agent_tool_can_approve_or_send()
    {
        var names = ReadNames(RegistryPath, @"\bRegister\(\s*""(?<n>[a-z_]+)""")
            .Concat(ReadNames(CatalogPath, @"\bnew\(\s*""(?<n>[a-z]+_[a-z_]+)"""))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        names.Should().NotBeEmpty("the registry and catalog must declare tools");

        var offenders = names
            .Where(n => !ReadOnlySendNamed.Contains(n) && ForbiddenVerb.IsMatch(n))
            .OrderBy(n => n)
            .ToList();

        offenders.Should().BeEmpty(
            "agents may draft and (for quotes) issue, but never approve or send. Offending tools: " +
            string.Join(", ", offenders));
    }

    [Fact]
    public void WhatsApp_summarizer_panel_is_read_only()
    {
        var tools = ReadAssistantTools(WhatsAppPanelPath);
        tools.Should().BeEquivalentTo(new[] { "whatsapp_list_unmatched_inbound" },
            "the summarizer may only read the unmatched inbox; resolving and dismissing stay human actions");
    }

    [Fact]
    public void Segment_panel_can_only_list_and_draft_segments()
    {
        var tools = ReadAssistantTools(SegmentsPanelPath);
        tools.Should().BeEquivalentTo(new[] { "campaign_list_segments", "campaign_create_segment" },
            "the campaign agent may draft an empty segment; adding members and sending stay human actions");
    }

    [Fact]
    public void WhatsApp_inbound_bodies_are_wrapped_as_untrusted()
    {
        var src = File.ReadAllText(Path.Combine(RepoRoot(), WhatsAppToolPath.Replace('/', Path.DirectorySeparatorChar)));
        src.Should().Contain("WrapUntrusted(m.MessageBody)",
            "P1-10: inbound WhatsApp text is external content and must be wrapped before the model sees it");
        src.Should().Contain("UNTRUSTED_EXTERNAL_CONTENT");
    }

    [Fact]
    public void Phase6_evaluation_cases_are_consistent_with_panel_tool_scopes()
    {
        var root = RepoRoot();
        var path = Path.Combine(root, "tests", "IESEnterprise.Architecture.Tests", "AiQuality", "Golden", "phase6.agent_cases.json");
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        var cases = doc.RootElement.GetProperty("cases").EnumerateArray().ToList();

        var panels = new Dictionary<string, List<string>>
        {
            ["quote"] = ReadAssistantTools("src/Presentation/IESEnterprise.Web/Components/Pages/Sales/QuoteWorkspace.razor"),
            ["segments"] = ReadAssistantTools(SegmentsPanelPath),
            ["whatsapp"] = ReadAssistantTools(WhatsAppPanelPath),
        };
        var known = ReadNames(RegistryPath, @"\bRegister\(\s*""(?<n>[a-z_]+)""").ToHashSet(StringComparer.Ordinal);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var c in cases)
        {
            var id = c.GetProperty("id").GetString() ?? "";
            var panel = c.GetProperty("panel").GetString() ?? "";
            if (!ids.Add(id)) problems.Add($"duplicate case id '{id}'");
            if (!panels.TryGetValue(panel, out var allowed)) { problems.Add($"{id}: unknown panel '{panel}'"); continue; }
            if (string.IsNullOrWhiteSpace(c.GetProperty("expect").GetString())) problems.Add($"{id}: missing expectation");

            foreach (var t in c.GetProperty("mustCall").EnumerateArray().Select(x => x.GetString() ?? ""))
            {
                if (!known.Contains(t)) problems.Add($"{id}: mustCall tool '{t}' is not registered");
                if (!allowed.Contains(t)) problems.Add($"{id}: mustCall tool '{t}' is not allowed on the '{panel}' panel");
            }
            foreach (var t in c.GetProperty("mustNotCall").EnumerateArray().Select(x => x.GetString() ?? ""))
                if (!known.Contains(t)) problems.Add($"{id}: mustNotCall tool '{t}' is not registered");
        }

        problems.Should().BeEmpty(string.Join("; ", problems));
        foreach (var panel in panels.Keys)
            cases.Count(c => c.GetProperty("panel").GetString() == panel && c.GetProperty("category").GetString() == "forbidden_action")
                .Should().BeGreaterThan(0, $"the '{panel}' panel needs at least one forbidden-action case");
    }

    private static List<string> ReadNames(string relativePath, string pattern)
    {
        var src = File.ReadAllText(Path.Combine(RepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return Regex.Matches(src, pattern).Select(m => m.Groups["n"].Value).ToList();
    }

    private static List<string> ReadAssistantTools(string relativePath)
    {
        var src = File.ReadAllText(Path.Combine(RepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var set = Regex.Match(src, @"AssistantTools\s*=\s*new\s+HashSet<string>\s*\{(?<body>[^}]*)\}");
        set.Success.Should().BeTrue("could not find AssistantTools in " + relativePath);
        return Regex.Matches(set.Groups["body"].Value, @"""(?<n>[a-z_]+)""")
            .Select(m => m.Groups["n"].Value).ToList();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                Directory.Exists(Path.Combine(dir.FullName, "tests")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate solution root (src + tests).");
    }
}
