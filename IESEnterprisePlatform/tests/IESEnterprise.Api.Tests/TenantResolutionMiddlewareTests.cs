using System.Security.Claims;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace IESEnterprise.Api.Tests;

/// <summary>
/// P1-11 / N7: a token issued for one tenant must never resolve to another tenant via the caller-controlled
/// X-Tenant-Slug header or subdomain.
/// </summary>
public sealed class TenantResolutionMiddlewareTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    private sealed class FakeTenantStore(params TenantSummary[] tenants) : ITenantStore
    {
        public int SlugLookups { get; private set; }

        public Task<TenantSummary?> FindBySlugAsync(string slug, CancellationToken cancellationToken = default)
        {
            SlugLookups++;
            return Task.FromResult(tenants.FirstOrDefault(t => t.Slug == slug));
        }

        public Task<TenantSummary?> FindByIdAsync(TenantId tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(tenants.FirstOrDefault(t => t.TenantId.Value == tenantId.Value));

        public Task<IReadOnlyList<TenantSummary>> GetAllActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TenantSummary>>(tenants);
    }

    private static TenantSummary Tenant(Guid id, string slug, TenantSummaryStatus status = TenantSummaryStatus.Active) =>
        new()
        {
            TenantId = new TenantId(id),
            Slug = slug,
            CompanyName = slug,
            Tier = TenantTier.Standard,
            Status = status,
        };

    private static ClaimsPrincipal Authenticated(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, authenticationType: "test"));

    private sealed record Outcome(int StatusCode, bool NextCalled, TenantContext Context, FakeTenantStore Store);

    private static async Task<Outcome> RunAsync(
        FakeTenantStore store, string path, string? slugHeader, ClaimsPrincipal? user)
    {
        var http = new DefaultHttpContext();
        http.Request.Path = path;
        http.Request.Host = new HostString("localhost");
        http.Response.Body = new MemoryStream();
        if (slugHeader is not null) http.Request.Headers["X-Tenant-Slug"] = slugHeader;
        if (user is not null) http.User = user;

        var nextCalled = false;
        var middleware = new TenantResolutionMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<TenantResolutionMiddleware>.Instance);

        var context = new TenantContext();
        await middleware.InvokeAsync(http, context, store);
        return new Outcome(http.Response.StatusCode, nextCalled, context, store);
    }

    private static FakeTenantStore TwoTenants() =>
        new(Tenant(TenantA, "alpha"), Tenant(TenantB, "bravo"));

    [Fact]
    public async Task A_token_for_tenant_A_cannot_resolve_tenant_B_through_the_slug_header()
    {
        var result = await RunAsync(TwoTenants(), "/api/crm/leads", "bravo",
            Authenticated(new Claim("tenant_id", TenantA.ToString())));

        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        Assert.False(result.NextCalled);
        Assert.False(result.Context.IsResolved);
    }

    [Fact]
    public async Task A_token_for_the_resolved_tenant_passes_and_resolves_the_context()
    {
        var result = await RunAsync(TwoTenants(), "/api/crm/leads", "alpha",
            Authenticated(new Claim("tenant_id", TenantA.ToString())));

        Assert.True(result.NextCalled);
        Assert.True(result.Context.IsResolved);
        Assert.Equal(TenantA, result.Context.CurrentTenantId.Value);
        Assert.Equal("alpha", result.Context.CurrentTenantSlug);
    }

    [Fact]
    public async Task Anonymous_callers_are_not_blocked_by_the_token_check()
    {
        var result = await RunAsync(TwoTenants(), "/api/crm/leads", "bravo", user: null);

        Assert.True(result.NextCalled);
        Assert.Equal(TenantB, result.Context.CurrentTenantId.Value);
    }

    [Fact]
    public async Task A_platform_operator_token_without_a_tenant_claim_can_use_any_tenant()
    {
        var result = await RunAsync(TwoTenants(), "/api/crm/leads", "bravo",
            Authenticated(new Claim("sub", Guid.NewGuid().ToString())));

        Assert.True(result.NextCalled);
        Assert.Equal(TenantB, result.Context.CurrentTenantId.Value);
    }

    [Fact]
    public async Task An_unknown_tenant_slug_returns_404()
    {
        var result = await RunAsync(TwoTenants(), "/api/crm/leads", "nope",
            Authenticated(new Claim("tenant_id", TenantA.ToString())));

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
        Assert.False(result.NextCalled);
    }

    [Fact]
    public async Task A_suspended_tenant_is_blocked_even_for_its_own_token()
    {
        var store = new FakeTenantStore(Tenant(TenantA, "alpha", TenantSummaryStatus.Suspended));

        var result = await RunAsync(store, "/api/crm/leads", "alpha",
            Authenticated(new Claim("tenant_id", TenantA.ToString())));

        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        Assert.False(result.NextCalled);
    }

    [Fact]
    public async Task A_tenant_that_is_still_provisioning_returns_503()
    {
        var store = new FakeTenantStore(Tenant(TenantA, "alpha", TenantSummaryStatus.Provisioning));

        var result = await RunAsync(store, "/api/crm/leads", "alpha", user: null);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, result.StatusCode);
        Assert.False(result.NextCalled);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/connect/token")]
    [InlineData("/api/tenants")]
    public async Task Excluded_infrastructure_routes_skip_tenant_resolution(string path)
    {
        var result = await RunAsync(TwoTenants(), path, slugHeader: null, user: null);

        Assert.True(result.NextCalled);
        Assert.Equal(0, result.Store.SlugLookups);
        Assert.False(result.Context.IsResolved);
    }
}
