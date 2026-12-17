using System.Security.Claims;
using IESEnterprise.SalesManagement.Application.Commands;

namespace IESEnterprise.SalesManagement.Tests;

/// <summary>P1-08 / SLS-14: approval role from ALL role claims; admin aliases map to Executive.</summary>
public sealed class ApproverRoleResolverTests
{
    [Fact]
    public void Seeded_role_with_a_space_resolves_to_the_canonical_sales_rep_role()
    {
        var role = ApproverRoleResolver.ResolveHighestApproverRole(["Sales Representative"]);

        Assert.Equal("SalesRepresentative", role);
    }

    [Fact]
    public void The_highest_recognised_role_wins_regardless_of_claim_order()
    {
        var role = ApproverRoleResolver.ResolveHighestApproverRole(
            ["Security Administrator", "Sales Representative", "Financial Controller", "Sales Manager / Director"]);

        Assert.Equal("Financial Controller", role);
    }

    [Fact]
    public void Matching_ignores_case_and_spacing()
    {
        var role = ApproverRoleResolver.ResolveHighestApproverRole(["enterpriseadministrator"]);

        Assert.Equal("EnterpriseAdministrator", role);
    }

    [Theory]
    [InlineData("IES Administrator")]
    [InlineData("IESAdministrator")]
    [InlineData("Tenant / Platform Admin")]
    [InlineData("Platform Admin")]
    [InlineData("Administrator")]
    public void Admin_aliases_resolve_to_EnterpriseAdministrator(string claim)
    {
        var role = ApproverRoleResolver.ResolveHighestApproverRole([claim]);

        Assert.Equal("EnterpriseAdministrator", role);
    }

    [Fact]
    public void ResolveFromPrincipal_reads_role_and_ClaimTypes_Role()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("role", "Sales Representative"),
            new Claim(ClaimTypes.Role, "IES Administrator"),
        ], authenticationType: "test");

        var principal = new ClaimsPrincipal(identity);
        var role = ApproverRoleResolver.ResolveFromPrincipal(principal);

        Assert.Equal("EnterpriseAdministrator", role);
    }

    [Theory]
    [InlineData("Security Administrator")]
    [InlineData("garbage")]
    [InlineData("")]
    public void Unrecognised_roles_resolve_to_empty_so_the_handler_fails_closed(string claim)
    {
        var role = ApproverRoleResolver.ResolveHighestApproverRole([claim]);

        Assert.Equal(string.Empty, role);
    }

    [Fact]
    public void No_role_claims_resolve_to_empty()
    {
        Assert.Equal(string.Empty, ApproverRoleResolver.ResolveHighestApproverRole([]));
    }
}
