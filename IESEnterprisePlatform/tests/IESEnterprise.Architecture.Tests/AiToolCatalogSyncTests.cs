using System.Text.RegularExpressions;
using FluentAssertions;

namespace IESEnterprise.Architecture.Tests;

/// P2-04 — drift guard for the three hand-maintained copies of the AI tool contract:
///   1. McpToolCatalog            (Api-side definition/scoping, AiFramework)
///   2. AiToolRegistry.Build()    (Web-side live registry)
///   3. AiWorkflowRunApprovedConsumer (Api-side executor)
/// Source-level contract test: parses the three files, so no project references are needed.
public sealed class AiToolCatalogSyncTests
{
    private const string CatalogPath = "src/Platform/IESEnterprise.Platform.AiFramework/Services/Ai/McpToolCatalog.cs";
    private const string RegistryPath = "src/Presentation/IESEnterprise.Web/Services/AI/AiToolRegistry.cs";
    private const string ExecutorPath = "src/AiOrchestration/IESEnterprise.AiOrchestration/Infrastructure/Messaging/AiWorkflowRunApprovedConsumer.cs";

    // Executor-only args that are server-injected, not LLM-supplied.
    // TODO(P1): attribute these from the approved run's requester, then delete this entry.
    private static readonly Dictionary<string, string[]> ServerInjectedArgs = new()
    {
        ["crm_advance_opportunity_stage"] = ["changedByUserId", "changedByUserName"],
    };

    // Tools the executor knowingly cannot run yet. Must still throw NotImplementedException.
    private static readonly string[] KnownUnimplementedInExecutor = ["crm_upload_opportunity_attachment"];

    private sealed record Prop(string Type, bool Required);

    [Fact]
    public void Parsers_must_find_the_tools_so_the_drift_checks_cannot_pass_vacuously()
    {
        Catalog().Names.Should().HaveCountGreaterThan(25, "the catalog parser found almost nothing — the file layout changed");
        Registry().Names.Should().HaveCountGreaterThan(25, "the registry parser found almost nothing — the file layout changed");
        Executor().Keys.Should().HaveCountGreaterThan(25, "the executor parser found almost nothing — the file layout changed");
    }

    [Fact]
    public void Catalog_registry_and_executor_must_expose_the_same_tool_names()
    {
        var cat = Catalog().Names.ToHashSet();
        var reg = Registry().Names.ToHashSet();
        var exe = Executor().Keys.ToHashSet();

        var problems = new List<string>();
        problems.AddRange(cat.Except(reg).Select(n => $"{n}: in McpToolCatalog but not registered in AiToolRegistry"));
        problems.AddRange(reg.Except(cat).Select(n => $"{n}: registered in AiToolRegistry but missing from McpToolCatalog"));
        problems.AddRange(cat.Except(exe).Select(n => $"{n}: in McpToolCatalog but has no executor branch"));
        problems.AddRange(exe.Except(cat).Select(n => $"{n}: executor branch for a tool not in McpToolCatalog"));

        problems.Should().BeEmpty(Format(problems));
    }

    [Fact]
    public void Write_flags_must_match_between_catalog_and_registry()
    {
        var catWrites = Catalog().WriteNames;
        var reg = Registry();
        var regWrites = reg.WriteFlags.Where(kv => kv.Value == true).Select(kv => kv.Key).ToHashSet();

        var problems = new List<string>();
        problems.AddRange(reg.WriteFlags.Where(kv => kv.Value is null)
            .Select(kv => $"{kv.Key}: no literal isWrite: true/false found in AiToolRegistry"));
        problems.AddRange(catWrites.Except(regWrites).Select(n => $"{n}: WriteToolNames says write, registry says read-only"));
        problems.AddRange(regWrites.Except(catWrites).Select(n => $"{n}: registry says write, McpToolCatalog.WriteToolNames omits it"));

        problems.Should().BeEmpty(Format(problems));
    }

    [Fact]
    public void Schemas_must_match_between_catalog_and_registry()
    {
        var cat = Catalog().Schemas;
        var reg = Registry().Schemas;
        var problems = new List<string>();

        foreach (var (tool, catProps) in cat)
        {
            if (!reg.TryGetValue(tool, out var regProps)) continue;
            foreach (var p in catProps.Keys.Union(regProps.Keys).Order())
            {
                var inCat = catProps.TryGetValue(p, out var c);
                var inReg = regProps.TryGetValue(p, out var r);
                if (inCat != inReg) problems.Add($"{tool}.{p}: present in {(inCat ? "catalog only" : "registry only")}");
                else if (c != r) problems.Add($"{tool}.{p}: catalog={c} registry={r}");
            }
        }

        problems.Should().BeEmpty(Format(problems));
    }

    [Fact]
    public void Executor_must_read_exactly_the_arguments_the_catalog_schema_advertises()
    {
        var schemas = Catalog().Schemas;
        var exec = Executor();
        var problems = new List<string>();

        foreach (var (tool, reads) in exec)
        {
            if (!schemas.TryGetValue(tool, out var props)) continue;
            if (KnownUnimplementedInExecutor.Contains(tool)) continue;

            var injected = ServerInjectedArgs.GetValueOrDefault(tool) ?? [];

            foreach (var arg in reads.Except(props.Keys).Except(injected))
                problems.Add($"{tool}: executor reads '{arg}' which the schema never offers the LLM (schema: {string.Join(", ", props.Keys)})");

            foreach (var req in props.Where(p => p.Value.Required).Select(p => p.Key).Except(reads))
                problems.Add($"{tool}: required schema arg '{req}' is never read by the executor");

            foreach (var opt in props.Where(p => !p.Value.Required).Select(p => p.Key).Except(reads))
                problems.Add($"{tool}: optional schema arg '{opt}' is silently dropped by the executor");
        }

        problems.Should().BeEmpty(Format(problems));
    }

    [Fact]
    public void Known_unimplemented_exemptions_must_still_be_unimplemented()
    {
        var blocks = ExecutorBlocks();
        var stale = KnownUnimplementedInExecutor
            .Where(t => !blocks.TryGetValue(t, out var body) || !body.Contains("NotImplementedException"))
            .ToList();

        stale.Should().BeEmpty("these exemptions are stale — remove them from KnownUnimplementedInExecutor: " + string.Join(", ", stale));
    }

    // ───────────────────────── parsing ─────────────────────────

    private static string Format(List<string> problems) =>
        problems.Count == 0 ? "" : "AI tool contract drift:\n  - " + string.Join("\n  - ", problems);

    private static string Read(string relative) =>
        File.ReadAllText(Path.Combine(RepoRoot(), relative.Replace('/', Path.DirectorySeparatorChar)));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src")) && Directory.Exists(Path.Combine(dir.FullName, "tests")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate the solution root (a folder containing both 'src' and 'tests').");
    }

    private static readonly Regex PropRegex = new("""\("(\w+)",\s*"(\w+)",\s*(true|false)\)""", RegexOptions.Compiled);

    private static string Balanced(string s, int open)
    {
        var depth = 0;
        for (var i = open; i < s.Length; i++)
        {
            if (s[i] == '(') depth++;
            else if (s[i] == ')' && --depth == 0) return s.Substring(open, i - open + 1);
        }
        throw new InvalidOperationException("Unbalanced parentheses while parsing Schema(...).");
    }

    private static Dictionary<string, Prop> ParseSchema(string text)
    {
        var idx = text.IndexOf("Schema(", StringComparison.Ordinal);
        if (idx < 0) return new();
        var inner = Balanced(text, idx + "Schema".Length);
        return PropRegex.Matches(inner).ToDictionary(m => m.Groups[1].Value, m => new Prop(m.Groups[2].Value, m.Groups[3].Value == "true"));
    }

    private static Dictionary<string, string> SplitByTool(string text, Regex headRegex)
    {
        var matches = headRegex.Matches(text);
        var result = new Dictionary<string, string>();
        for (var i = 0; i < matches.Count; i++)
        {
            var start = matches[i].Index + matches[i].Length;
            var end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
            result[matches[i].Groups[1].Value] = text.Substring(start, end - start);
        }
        return result;
    }

    private sealed record CatalogData(IReadOnlyList<string> Names, IReadOnlyDictionary<string, Dictionary<string, Prop>> Schemas, HashSet<string> WriteNames);

    private static CatalogData Catalog()
    {
        var src = Read(CatalogPath);
        var allStart = src.IndexOf("All {", StringComparison.Ordinal);
        var writeStart = src.IndexOf("WriteToolNames", StringComparison.Ordinal);
        var schemaFn = src.IndexOf("private static string Schema", StringComparison.Ordinal);
        allStart.Should().BeGreaterThan(-1); writeStart.Should().BeGreaterThan(allStart); schemaFn.Should().BeGreaterThan(writeStart);

        var tools = SplitByTool(src.Substring(allStart, writeStart - allStart), new Regex("""\bnew\("(\w+)",""", RegexOptions.Compiled));
        var writes = Regex.Matches(src.Substring(writeStart, schemaFn - writeStart), @"""(\w+)""").Select(m => m.Groups[1].Value).ToHashSet();
        return new(tools.Keys.ToList(), tools.ToDictionary(kv => kv.Key, kv => ParseSchema(kv.Value)), writes);
    }

    private sealed record RegistryData(IReadOnlyList<string> Names, IReadOnlyDictionary<string, Dictionary<string, Prop>> Schemas, IReadOnlyDictionary<string, bool?> WriteFlags);

    private static RegistryData Registry()
    {
        var tools = SplitByTool(Read(RegistryPath), new Regex("""\bRegister\("(\w+)",""", RegexOptions.Compiled));
        var flags = tools.ToDictionary(kv => kv.Key, kv =>
        {
            var m = Regex.Match(kv.Value, @"isWrite:\s*(true|false)");
            return m.Success ? (bool?)(m.Groups[1].Value == "true") : null;
        });
        return new(tools.Keys.ToList(), tools.ToDictionary(kv => kv.Key, kv => ParseSchema(kv.Value)), flags);
    }

    private static Dictionary<string, string> ExecutorBlocks() =>
        SplitByTool(Read(ExecutorPath), new Regex("""if \(toolName == "(\w+)"\)""", RegexOptions.Compiled));

    private static readonly Regex ArgRegex = new("""GetProperty\("(\w+)"\)|\bOpt\w+\(args,\s*"(\w+)"\)""", RegexOptions.Compiled);

    private static Dictionary<string, HashSet<string>> Executor() =>
        ExecutorBlocks().ToDictionary(
            kv => kv.Key,
            kv => ArgRegex.Matches(kv.Value).Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToHashSet());
}