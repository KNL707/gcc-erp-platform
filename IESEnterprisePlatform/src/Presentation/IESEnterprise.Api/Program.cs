using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using MassTransit;
using OpenIddict.Abstractions;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// ── Multi-tenancy ─────────────────────────────────────────────────────────────
builder.Services.AddMultitenancy();

// ── MassTransit with RabbitMQ transport ──────────────────────────────────────
builder.Services.AddMassTransit(x =>
{
    x.UsingRabbitMq((ctx, cfg) =>
    {
        var connectionString = builder.Configuration.GetConnectionString("rabbitmq");
        if (!string.IsNullOrEmpty(connectionString))
            cfg.Host(new Uri(connectionString));
        else
            cfg.Host("localhost", "/", h =>
            {
                h.Username("guest");
                h.Password("guest");
            });

        cfg.ConfigureEndpoints(ctx);
    });
});

// ── Provisioning ──────────────────────────────────────────────────────────────
builder.Services.AddProvisioning(builder.Configuration);

// ── Caching ───────────────────────────────────────────────────────────────────
builder.Services.AddMemoryCache();

// ── OpenIddict — IDP Server ───────────────────────────────────────────────────
// Configures the API as the OpenID Connect authorization server.
// PlatformDbContext stores applications, authorizations, scopes and tokens.
// Web and OpsPortal apps are pre-seeded as client applications.
builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        options.UseEntityFrameworkCore()
               .UseDbContext<PlatformDbContext>();
    })
    .AddServer(options =>
    {
        // Token endpoints
        options.SetAuthorizationEndpointUris("/connect/authorize")
               .SetTokenEndpointUris("/connect/token")
               .SetUserInfoEndpointUris("/connect/userinfo")
               .SetEndSessionEndpointUris("/connect/logout")
               .SetIntrospectionEndpointUris("/connect/introspect");

        // Flows enabled
        options.AllowAuthorizationCodeFlow()
               .AllowRefreshTokenFlow()
               .AllowClientCredentialsFlow();

        // Token lifetimes
        options.SetAccessTokenLifetime(TimeSpan.FromHours(8))
               .SetRefreshTokenLifetime(TimeSpan.FromDays(14))
               .SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(5));

        // Development certificates — replace with real certs in production
        options.AddDevelopmentEncryptionCertificate()
               .AddDevelopmentSigningCertificate();

        options.UseAspNetCore()
               .EnableAuthorizationEndpointPassthrough()
               .EnableTokenEndpointPassthrough()
               .EnableUserInfoEndpointPassthrough()
               .EnableEndSessionEndpointPassthrough()
               .EnableStatusCodePagesIntegration();

        // Register custom claims that will be included in tokens
        options.RegisterScopes(
            OpenIddictConstants.Scopes.OpenId,
            OpenIddictConstants.Scopes.Profile,
            OpenIddictConstants.Scopes.Email,
            OpenIddictConstants.Scopes.Roles,
            OpenIddictConstants.Scopes.OfflineAccess);
    })
    .AddValidation(options =>
    {
        options.UseLocalServer();
        options.UseAspNetCore();
    });

builder.Services.AddOpenApi();
builder.Services.AddAuthentication();
builder.Services.AddAuthorization();

// ── Seed OpenIddict client applications on startup ────────────────────────────
builder.Services.AddHostedService<OpenIddictSeeder>();

// ── Seed dev tenant on first startup ─────────────────────────────────────────
// Creates slug "demo" if no tenants exist. Dev only — no-op in production.
builder.Services.AddHostedService<IESEnterprise.Platform.Provisioning.Infrastructure.DevTenantSeeder>();

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseTenantResolution();
app.UseAuthorization();

// OpenIddict endpoints — must be mapped for the OIDC flow to work
app.MapGet("/connect/authorize", () => Results.Challenge());
app.MapPost("/connect/token", () => Results.Challenge());
app.MapGet("/connect/userinfo", () => Results.Challenge());
app.MapPost("/connect/logout", () => Results.SignOut());

app.Run();

// ── OpenIddict application seeder ─────────────────────────────────────────────
/// <summary>
/// Seeds the ies-web and ies-opsportal client applications into the OpenIddict
/// application store on first startup. Idempotent — skips if already registered.
/// </summary>
public sealed class OpenIddictSeeder(IServiceProvider serviceProvider) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var manager = scope.ServiceProvider
            .GetRequiredService<IOpenIddictApplicationManager>();

        // ── ies-web (Blazor tenant-facing app) ────────────────────────────────
        if (await manager.FindByClientIdAsync("ies-web", cancellationToken) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = "ies-web",
                ClientSecret = "WebAppSecret-Change-In-Production",
                DisplayName = "IES Enterprise Web",
                ClientType = OpenIddictConstants.ClientTypes.Confidential,
                ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
                RedirectUris =
                {
                    new Uri("https://localhost:7111/signin-oidc"),
                    new Uri("http://localhost:5089/signin-oidc"),
                },
                PostLogoutRedirectUris =
                {
                    new Uri("https://localhost:7111/signout-callback-oidc"),
                    new Uri("http://localhost:5089/signout-callback-oidc"),
                },
                Permissions =
                {
                    OpenIddictConstants.Permissions.Endpoints.Authorization,
                    OpenIddictConstants.Permissions.Endpoints.Token,
                    OpenIddictConstants.Permissions.Endpoints.EndSession,
                    OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                    OpenIddictConstants.Permissions.GrantTypes.RefreshToken,
                    OpenIddictConstants.Permissions.ResponseTypes.Code,
                    OpenIddictConstants.Permissions.Scopes.Email,
                    OpenIddictConstants.Permissions.Scopes.Profile,
                    OpenIddictConstants.Permissions.Scopes.Roles,
                    $"{OpenIddictConstants.Permissions.Prefixes.Scope}offline_access",
                },
            }, cancellationToken);
        }

        // ── ies-opsportal (Blazor ops admin app) ──────────────────────────────
        if (await manager.FindByClientIdAsync("ies-opsportal", cancellationToken) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = "ies-opsportal",
                ClientSecret = "OpsPortalSecret-Change-In-Production",
                DisplayName = "IES Enterprise Ops Portal",
                ClientType = OpenIddictConstants.ClientTypes.Confidential,
                ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
                RedirectUris =
                {
                    new Uri("https://localhost:7016/signin-oidc"),
                    new Uri("http://localhost:5298/signin-oidc"),
                },
                PostLogoutRedirectUris =
                {
                    new Uri("https://localhost:7016/signout-callback-oidc"),
                    new Uri("http://localhost:5298/signout-callback-oidc"),
                },
                Permissions =
                {
                    OpenIddictConstants.Permissions.Endpoints.Authorization,
                    OpenIddictConstants.Permissions.Endpoints.Token,
                    OpenIddictConstants.Permissions.Endpoints.EndSession,
                    OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                    OpenIddictConstants.Permissions.GrantTypes.RefreshToken,
                    OpenIddictConstants.Permissions.ResponseTypes.Code,
                    OpenIddictConstants.Permissions.Scopes.Email,
                    OpenIddictConstants.Permissions.Scopes.Profile,
                    OpenIddictConstants.Permissions.Scopes.Roles,
                    $"{OpenIddictConstants.Permissions.Prefixes.Scope}offline_access",
                },
            }, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}