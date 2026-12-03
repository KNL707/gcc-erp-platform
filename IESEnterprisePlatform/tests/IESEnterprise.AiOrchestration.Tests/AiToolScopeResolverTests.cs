using IESEnterprise.Platform.AiFramework.Services.Ai;

namespace IESEnterprise.AiOrchestration.Tests;

/// <summary>P3-01: role-to-tool scoping used for both chat and workflow approval.</summary>
public sealed class AiToolScopeResolverTests
{
    private static readonly string[] Tools =
        ["crm_list_leads", "crm_create_lead", "sales_list_products", "sales_create_quote", "campaign_list_segments"];

    private static IReadOnlySet<string> Resolve(params string[] roles) => AiToolScopeResolver.Resolve(roles, Tools);

    [Theory]
    [InlineData("Tenant / Platform Admin")]
    [InlineData("Security Administrator")]
    [InlineData("CRM System Administrator")]
    [InlineData("security administrator")]   // case-insensitive
    public void Super_admin_roles_get_every_tool(string role) =>
        Assert.Equal(Tools.Length, Resolve(role).Count);

    [Fact]
    public void Crm_role_gets_only_crm_tools() =>
        Assert.Equal(new[] { "crm_create_lead", "crm_list_leads" }, Resolve("CRM Manager").OrderBy(x => x));

    [Fact]
    public void Sales_role_gets_only_sales_tools() =>
        Assert.Equal(new[] { "sales_create_quote", "sales_list_products" }, Resolve("Sales Representative").OrderBy(x => x));

    [Fact]
    public void Multiple_roles_union_their_scopes()
    {
        var scope = Resolve("CRM Manager", "Campaign Coordinator");
        Assert.Contains("crm_list_leads", scope);
        Assert.Contains("campaign_list_segments", scope);
        Assert.DoesNotContain("sales_create_quote", scope);
    }

    [Fact]
    public void No_roles_means_no_tools() => Assert.Empty(Resolve());

    [Fact]
    public void Unrelated_roles_mean_no_tools() => Assert.Empty(Resolve("Viewer", "Auditor"));

    [Fact]
    public void Matching_is_case_insensitive() =>
        Assert.Contains("crm_list_leads", Resolve("crm manager"));

    [Fact]
    public void Result_lookup_is_case_insensitive() =>
        Assert.Contains("CRM_LIST_LEADS", Resolve("CRM Manager"));

    /// <summary>
    /// Characterisation of a KNOWN limitation (flagged in the class comment): matching is by role-NAME keyword,
    /// so any role whose name merely contains "crm" gets every crm_ tool. If scoping moves to real permission
    /// strings, delete this test.
    /// </summary>
    [Fact]
    public void Known_limitation_any_role_name_containing_crm_grants_crm_tools() =>
        Assert.Contains("crm_create_lead", Resolve("Pre-CRM Reporting Only"));
}
