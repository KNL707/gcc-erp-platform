using Xunit;

namespace IESEnterprise.Architecture.Tests.ToolCatalog;

/// <summary>
/// Proves the drift detector detects drift. These run on embedded samples and do not touch the repository, so they
/// stay valid even if the real files change shape.
/// </summary>
public sealed class ToolCatalogParserTests
{
    private const string GoodExecutor = """
        if (toolName == "crm_advance_opportunity_stage")
        {
            var id = args.GetProperty("opportunityId").GetGuid();
            var s = args.GetProperty("newStage").GetString();
        }
        if (toolName == "sales_list_products")
        {
            var q = OptStr(args, "search");
        }
        """;

    private const string GoodCatalog = """
        new("crm_advance_opportunity_stage", "Advance", "{\"properties\":{\"opportunityId\":{},\"newStage\":{}}}"),
        new("sales_list_products", "List", "{\"properties\":{\"search\":{}}}"),
        """;

    private static ToolSources Sources(string catalog, string registry, string executor,
        IEnumerable<string>? mcp = null, IReadOnlyList<string>? unnamed = null)
    {
        var mcpSet = (mcp ?? new[] { "crm_advance_opportunity_stage", "sales_list_products" }).ToHashSet();
        var prefixes = ToolCatalogComparer.PrefixesOf(mcpSet);
        return new ToolSources(mcpSet, unnamed ?? Array.Empty<string>(),
            ToolSourceScanner.BlocksByToolLiteral(catalog, prefixes),
            ToolSourceScanner.BlocksByToolLiteral(registry, prefixes),
            ToolSourceScanner.SplitExecutorBlocks(executor));
    }

    [Fact]
    public void Consistent_sources_pass()
    {
        var f = ToolCatalogComparer.Compare(Sources(GoodCatalog, GoodCatalog, GoodExecutor), ToolSyncAllowlist.Empty);
        Assert.True(f.Count == 0, string.Join(Environment.NewLine, f));
    }

    [Fact]
    public void Argument_rename_between_catalog_and_executor_is_detected()
    {
        // The M1 bug: executor reads nextStage, catalog says newStage.
        var drifted = GoodExecutor.Replace("\"newStage\"", "\"nextStage\"");
        var f = ToolCatalogComparer.Compare(Sources(GoodCatalog, GoodCatalog, drifted), ToolSyncAllowlist.Empty);
        Assert.Contains(f, x => x.StartsWith("[args]") && x.Contains("nextStage"));
    }

    [Fact]
    public void Comment_that_mentions_the_old_name_is_not_counted()
    {
        var withComment = GoodExecutor.Replace("var s =", "// was wrongly nextStage\n            var s =");
        var f = ToolCatalogComparer.Compare(Sources(GoodCatalog, GoodCatalog, withComment), ToolSyncAllowlist.Empty);
        Assert.True(f.Count == 0, string.Join(Environment.NewLine, f));
    }

    [Fact]
    public void Catalog_tool_without_executor_handler_is_detected()
    {
        var catalog = GoodCatalog + "\nnew(\"sales_create_quote\", \"Create\", \"{}\"),";
        var f = ToolCatalogComparer.Compare(
            Sources(catalog, GoodCatalog, GoodExecutor, new[] { "crm_advance_opportunity_stage", "sales_list_products", "sales_create_quote" }),
            ToolSyncAllowlist.Empty);
        Assert.Contains(f, x => x.StartsWith("[catalog->executor]") && x.Contains("sales_create_quote"));
    }

    [Fact]
    public void Mcp_tool_missing_from_catalog_is_detected_and_can_be_allow_listed()
    {
        var mcp = new[] { "crm_advance_opportunity_stage", "sales_list_products", "crm_internal_tool" };
        var f = ToolCatalogComparer.Compare(Sources(GoodCatalog, GoodCatalog, GoodExecutor, mcp), ToolSyncAllowlist.Empty);
        Assert.Contains(f, x => x.StartsWith("[mcp->catalog]") && x.Contains("crm_internal_tool"));

        var allow = ToolSyncAllowlist.Empty with
        {
            NotExposedToAgents = new Dictionary<string, string> { ["crm_internal_tool"] = "human only" }
        };
        Assert.True(ToolCatalogComparer.Compare(Sources(GoodCatalog, GoodCatalog, GoodExecutor, mcp), allow).Count == 0);
    }

    [Fact]
    public void Stale_allow_list_entry_fails()
    {
        var allow = ToolSyncAllowlist.Empty with
        {
            NotExposedToAgents = new Dictionary<string, string> { ["crm_gone"] = "obsolete" }
        };
        var f = ToolCatalogComparer.Compare(Sources(GoodCatalog, GoodCatalog, GoodExecutor), allow);
        Assert.Contains(f, x => x.StartsWith("[allowlist]") && x.Contains("crm_gone"));
    }

    [Fact]
    public void Approve_tool_exposed_to_agents_is_detected()
    {
        var catalog = GoodCatalog + "\nnew(\"sales_approve_quote\", \"Approve\", \"{}\"),";
        var f = ToolCatalogComparer.Compare(
            Sources(catalog, GoodCatalog, GoodExecutor, new[] { "crm_advance_opportunity_stage", "sales_list_products", "sales_approve_quote" }),
            ToolSyncAllowlist.Empty);
        Assert.Contains(f, x => x.StartsWith("[policy]") && x.Contains("sales_approve_quote"));
    }

    [Fact]
    public void Executor_reading_identity_from_args_is_detected()
    {
        var executor = GoodExecutor.Replace("var q = OptStr(args, \"search\");",
            "var q = OptStr(args, \"search\"); var by = OptGuid(args, \"changedByUserId\");");
        var f = ToolCatalogComparer.Compare(Sources(GoodCatalog, GoodCatalog, executor), ToolSyncAllowlist.Empty);
        Assert.Contains(f, x => x.StartsWith("[identity]") && x.Contains("changedByUserId"));
    }

    [Fact]
    public void Mcp_tool_without_explicit_name_is_reported()
    {
        var (named, unnamed) = ToolSourceScanner.ExtractMcpTools(
            """
            [McpServerTool(Name = "crm_list_leads"), Description("x")] public Task A() => null!;
            [McpServerTool] public Task B() => null!;
            // [McpServerTool(Name = "crm_commented_out")]
            """, "Sample.cs");
        Assert.Equal(new[] { "crm_list_leads" }, named);
        Assert.Single(unnamed);
    }

    [Fact]
    public void Comment_stripper_keeps_slashes_inside_strings()
    {
        var stripped = ToolSourceScanner.StripComments("var u = \"http://x\"; // gone\nvar v = 1; /* gone */ var w = \"a\";");
        Assert.Contains("\"http://x\"", stripped);
        Assert.DoesNotContain("gone", stripped);
        Assert.Contains("var w = \"a\";", stripped);
    }
}