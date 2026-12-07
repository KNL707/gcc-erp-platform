using System.Text.RegularExpressions;

namespace IESEnterprise.Architecture.Tests.ToolCatalog;

/// <summary>Everything the comparer needs, already parsed. Tests build this from real files or from synthetic samples.</summary>
internal sealed record ToolSources(
    IReadOnlySet<string> McpTools,
    IReadOnlyList<string> UnnamedMcpTools,
    IReadOnlyDictionary<string, string> CatalogBlocks,
    IReadOnlyDictionary<string, string> RegistryBlocks,
    IReadOnlyDictionary<string, string> ExecutorBlocks);

/// <summary>Reviewed exceptions. Every entry needs a reason, and an entry that no longer matches anything fails the build.</summary>
internal sealed record ToolSyncAllowlist(
    IReadOnlyDictionary<string, string> NotExposedToAgents,
    IReadOnlyDictionary<string, string> CatalogNotExecutable,
    IReadOnlyDictionary<string, string> ExecutorOnly,
    IReadOnlyDictionary<(string Tool, string Arg), string> IdentityArgsAllowed)
{
    public static ToolSyncAllowlist Empty { get; } = new(
        new Dictionary<string, string>(), new Dictionary<string, string>(),
        new Dictionary<string, string>(), new Dictionary<(string, string), string>());
}

internal static class ToolCatalogComparer
{
    private static readonly Regex ForbiddenToolName = new("approve|delete", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex IdentityArg = new(
        @"^(tenantId|tenantSlug|businessUnitId|bearerToken|changedBy\w*|actor\w*|\w*UserId|\w*UserName)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static IReadOnlySet<string> PrefixesOf(IEnumerable<string> toolNames) =>
        toolNames.Where(n => n.Contains('_')).Select(n => n[..n.IndexOf('_')]).ToHashSet(StringComparer.Ordinal);

    public static List<string> Compare(ToolSources s, ToolSyncAllowlist allow)
    {
        var f = new List<string>();
        var catalog = s.CatalogBlocks.Keys.ToHashSet(StringComparer.Ordinal);
        var registry = s.RegistryBlocks.Keys.ToHashSet(StringComparer.Ordinal);
        var exec = s.ExecutorBlocks.Keys.ToHashSet(StringComparer.Ordinal);
        var prefixes = PrefixesOf(s.McpTools);
        var mcpAgent = s.McpTools.Where(n => n.Contains('_') && prefixes.Contains(n[..n.IndexOf('_')])).ToHashSet();

        // Tools that are intentionally not backed by [McpServerTool] (e.g. resource-backed).
        var mcpExempt = allow.ExecutorOnly.Keys
            .Concat(allow.CatalogNotExecutable.Keys)
            .ToHashSet(StringComparer.Ordinal);

        f.AddRange(s.UnnamedMcpTools);

        foreach (var t in exec.Where(t => !s.McpTools.Contains(t) && !mcpExempt.Contains(t)).Order())
            f.Add("[executor] handles '" + t + "' but no [McpServerTool(Name = \"" + t + "\")] exists.");
        foreach (var t in catalog.Where(t => !s.McpTools.Contains(t) && !mcpExempt.Contains(t)).Order())
            f.Add("[catalog] lists '" + t + "' but no [McpServerTool(Name = \"" + t + "\")] exists.");
        foreach (var t in registry.Where(t => !s.McpTools.Contains(t) && !mcpExempt.Contains(t)).Order())
            f.Add("[registry] registers '" + t + "' but no [McpServerTool(Name = \"" + t + "\")] exists.");

        var notExecutable = catalog.Where(t => !exec.Contains(t)).ToHashSet();
        var executorOnly = exec.Where(t => !catalog.Contains(t)).ToHashSet();
        var notExposed = mcpAgent.Where(t => !catalog.Contains(t)).ToHashSet();

        foreach (var t in notExecutable.Where(t => !allow.CatalogNotExecutable.ContainsKey(t)).Order())
            f.Add("[catalog->executor] '" + t + "' can be planned but the executor has no handler; a run containing it will fail.");
        foreach (var t in executorOnly.Where(t => !allow.ExecutorOnly.ContainsKey(t)).Order())
            f.Add("[executor->catalog] executor handles '" + t + "' but the catalog does not offer it (dead code or hidden capability).");
        foreach (var t in notExposed.Where(t => !allow.NotExposedToAgents.ContainsKey(t)).Order())
            f.Add("[mcp->catalog] MCP tool '" + t + "' is not in the catalog; add it or list it in NotExposedToAgents with a reason.");

        foreach (var t in allow.CatalogNotExecutable.Keys.Where(t => !notExecutable.Contains(t)).Order())
            f.Add("[allowlist] CatalogNotExecutable entry '" + t + "' is stale; remove it.");
        foreach (var t in allow.ExecutorOnly.Keys.Where(t => !executorOnly.Contains(t) && !catalog.Contains(t)).Order())
            f.Add("[allowlist] ExecutorOnly entry '" + t + "' is stale; remove it.");
        foreach (var t in allow.NotExposedToAgents.Keys.Where(t => !notExposed.Contains(t)).Order())
            f.Add("[allowlist] NotExposedToAgents entry '" + t + "' is stale; remove it.");

        foreach (var t in catalog.Concat(registry).Concat(exec).Distinct().Where(t => ForbiddenToolName.IsMatch(t)).Order())
            f.Add("[policy] '" + t + "' is exposed to agents but approve/delete tools must not be (human-only actions).");

        var usedIdentityAllows = new HashSet<(string, string)>();
        foreach (var (tool, block) in s.ExecutorBlocks.OrderBy(kv => kv.Key))
        {
            foreach (var arg in ToolSourceScanner.ExecutorArgs(block).Order())
            {
                var identityKey = (tool, arg);
                var identityAllowed = allow.IdentityArgsAllowed.ContainsKey(identityKey);

                if (IdentityArg.IsMatch(arg))
                {
                    if (identityAllowed) usedIdentityAllows.Add(identityKey);
                    else f.Add("[identity] executor reads '" + arg + "' from model-generated args for '" + tool + "'; identity must come from the token.");
                }

                // Server-injected / assignment-target args are allowed to be absent from LLM schemas.
                if (identityAllowed)
                    continue;

                if (s.CatalogBlocks.TryGetValue(tool, out var cat) && !ToolSourceScanner.MentionsArg(cat, arg))
                    f.Add("[args] '" + tool + "': executor reads '" + arg + "' but the catalog schema does not mention it (the M1 newStage/nextStage class of bug).");
                if (s.RegistryBlocks.TryGetValue(tool, out var reg) && !ToolSourceScanner.MentionsArg(reg, arg))
                    f.Add("[args] '" + tool + "': executor reads '" + arg + "' but the registry definition does not mention it.");
            }
        }
        foreach (var k in allow.IdentityArgsAllowed.Keys.Where(k => !usedIdentityAllows.Contains(k)).OrderBy(k => k.Tool))
            f.Add("[allowlist] IdentityArgsAllowed entry (" + k.Tool + ", " + k.Arg + ") is stale; remove it.");

        return f;
    }
}
