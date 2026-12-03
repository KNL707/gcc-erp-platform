using IESEnterprise.Api.Endpoints;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace IESEnterprise.Api.Tests;

/// <summary>P1-11: a request may not name a tenant other than the one it resolved to.</summary>
public sealed class TenantIdConsistencyFilterTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    private sealed class FakeTenantContext(bool resolved, Guid tenant) : ITenantContext
    {
        public TenantId CurrentTenantId => new(tenant);
        public string CurrentTenantSlug => "demo";
        public bool IsResolved => resolved;
    }

    private sealed record BodyWithTenant(Guid TenantId, string Name);
    private sealed record BodyWithoutTenant(string Name);

    private static async Task<object?> RunAsync(ITenantContext tenant, string? query, params object?[] args)
    {
        var http = new DefaultHttpContext();
        if (query is not null) http.Request.QueryString = new QueryString(query);

        var filter = new TenantIdConsistencyFilter(tenant);
        var invocation = new DefaultEndpointFilterInvocationContext(http, args);
        return await filter.InvokeAsync(invocation, _ => ValueTask.FromResult<object?>("next-called"));
    }

    private static void AssertForbidden(object? result) =>
        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<StatusCodeHttpResult>(result).StatusCode);

    [Fact]
    public async Task Body_for_a_different_tenant_is_forbidden()
    {
        var result = await RunAsync(new FakeTenantContext(true, TenantA), null, new BodyWithTenant(TenantB, "x"));

        AssertForbidden(result);
    }

    [Fact]
    public async Task Body_for_the_resolved_tenant_passes_through()
    {
        var result = await RunAsync(new FakeTenantContext(true, TenantA), null, new BodyWithTenant(TenantA, "x"));

        Assert.Equal("next-called", result);
    }

    [Fact]
    public async Task Query_tenantId_for_a_different_tenant_is_forbidden()
    {
        var result = await RunAsync(new FakeTenantContext(true, TenantA), $"?tenantId={TenantB}");

        AssertForbidden(result);
    }

    [Fact]
    public async Task Query_tenantId_for_the_resolved_tenant_passes_through()
    {
        var result = await RunAsync(new FakeTenantContext(true, TenantA), $"?tenantId={TenantA}");

        Assert.Equal("next-called", result);
    }

    [Fact]
    public async Task Empty_guid_tenant_in_the_body_is_not_treated_as_a_mismatch()
    {
        var result = await RunAsync(new FakeTenantContext(true, TenantA), null, new BodyWithTenant(Guid.Empty, "x"));

        Assert.Equal("next-called", result);
    }

    [Fact]
    public async Task Arguments_without_a_tenant_property_are_ignored()
    {
        var result = await RunAsync(new FakeTenantContext(true, TenantA), null, new BodyWithoutTenant("x"), Guid.NewGuid(), "text");

        Assert.Equal("next-called", result);
    }

    [Fact]
    public async Task Routes_excluded_from_tenant_resolution_are_left_alone()
    {
        var result = await RunAsync(new FakeTenantContext(false, TenantA), null, new BodyWithTenant(TenantB, "x"));

        Assert.Equal("next-called", result);
    }
}
