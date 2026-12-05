using System.Text.RegularExpressions;
using Xunit;

namespace IESEnterprise.Architecture.Tests.ToolCatalog;

/// <summary>
/// P2-04: the agent tool surface is declared in four places that were maintained by hand and have already drifted once
/// (M1: catalog said newStage, executor read nextStage). This test reads the four sources and fails CI on any mismatch:
///   1. [McpServerTool(Name = "...")]   in the McpServer project   (source of truth for what exists)
///   2. McpToolCatalog.cs               (what the workflow planner may propose)
///   3. AiToolRegistry.cs               (what the Web chat may call)
///   4. AiWorkflowRunApprovedConsumer.cs (what the executor can run)
/// It scans source text so the test project needs no reference to those assemblies.
/// Intentional differences go in <see cref="ToolCatalogAllowlist"/>, each with a reason.
/// </summary>
public sealed class ToolCatalogSyncTests
{
    private static readonly string[] KnownToolPrefixes =
        ["crm", "sales", "campaign", "activity", "marketing"];

    [Fact]
    public void Agent_tool_catalog_registry_executor_and_mcp_attributes_are_in_sync()
    {
        var sources = LoadRealSources();
        var failures = ToolCatalogComparer.Compare(sources, ToolCatalogAllowlist.Current);

        Assert.True(failures.Count == 0,
            "Agent tool drift detected (" + failures.Count + "):" + Environment.NewLine + " - " +
            string.Join(Environment.NewLine + " - ", failures));
    }

    [Fact]
    public void Parsers_find_tools_in_every_source_so_a_green_run_is_not_an_empty_run()
    {
        var s = LoadRealSources();
        Assert.True(s.McpTools.Count > 0, "No [McpServerTool(Name = ...)] found. The attribute scan is not matching the code.");
        Assert.True(s.CatalogBlocks.Count > 0, "No tool names found in McpToolCatalog.cs.");
        Assert.True(s.RegistryBlocks.Count > 0, "No tool names found in AiToolRegistry.cs.");
        Assert.True(s.ExecutorBlocks.Count > 0, "No toolName == blocks found in the executor.");
    }

    private static ToolSources LoadRealSources()
    {
        var root = FindSolutionRoot();
        var src = Path.Combine(root, "src");

        var catalogFile = FindSingle(src, "McpToolCatalog.cs");
        var registryFile = FindSingle(src, "AiToolRegistry.cs");
        var executorFile = FindSingle(src, "AiWorkflowRunApprovedConsumer.cs");

        var mcpFiles = EnumerateSource(src)
            .Where(p => p.Contains("IESEnterprise.McpServer", StringComparison.OrdinalIgnoreCase))
            .Where(p => File.ReadAllText(p).Contains("McpServerTool", StringComparison.Ordinal))
            .ToList();
        Assert.True(mcpFiles.Count > 0, "No files under IESEnterprise.McpServer contain [McpServerTool].");

        var named = new HashSet<string>(StringComparer.Ordinal);
        var unnamed = new List<string>();
        foreach (var file in mcpFiles)
        {
            var (n, u) = ToolSourceScanner.ExtractMcpTools(File.ReadAllText(file), Path.GetFileName(file));
            foreach (var name in n) named.Add(name);
            unnamed.AddRange(u);
        }

        // Always include known domain prefixes so catalog/registry tools are not dropped
        // when MCP attribute scan is incomplete for a subset of tools.
        var prefixes = new HashSet<string>(ToolCatalogComparer.PrefixesOf(named), StringComparer.Ordinal);
        foreach (var p in KnownToolPrefixes)
            prefixes.Add(p);

        return new ToolSources(
            named, unnamed,
            ToolSourceScanner.BlocksByToolLiteral(File.ReadAllText(catalogFile), prefixes),
            ToolSourceScanner.BlocksByToolLiteral(File.ReadAllText(registryFile), prefixes),
            ToolSourceScanner.SplitExecutorBlocks(File.ReadAllText(executorFile)));
    }

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "IESEnterprisePlatform.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new Xunit.Sdk.XunitException(
            "Could not find IESEnterprisePlatform.slnx above " + AppContext.BaseDirectory +
            ". This test must run from a full checkout; it is not skipped on purpose.");
    }

    private static IEnumerable<string> EnumerateSource(string root) =>
        Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                     && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

    private static string FindSingle(string root, string fileName)
    {
        var hits = EnumerateSource(root).Where(p => Path.GetFileName(p) == fileName).ToList();
        Assert.True(hits.Count == 1,
            hits.Count == 0
                ? fileName + " not found under " + root + ". If it was renamed, update this test."
                : fileName + " found " + hits.Count + " times (ambiguous): " + string.Join("; ", hits));
        return hits[0];
    }
}
