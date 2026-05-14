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
            cfg.Host("localhost",5672, "/", h =>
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
//
// ISSUER: must be a stable HTTPS URL that:
//   a) the discovery document advertises as "issuer"
//   b) matches exactly what the Blazor clients register as their Issuer
//
// We do NOT use services__api__https__0 here — Aspire assigns random ports and
// those env vars are only reliable for the Blazor apps' own HTTP client calls,
// not for pinning a stable OIDC issuer identity.
//
// Instead: set a fixed HTTPS URL in appsettings.Development.json:
//   "OpenIddict": { "Issuer": "https://localhost:7262" }
// The port 7262 must match the API's applicationUrl in launchSettings.json.
//
// Production: set via environment variable or Azure Key Vault — never hardcode.
var issuerUrl =
    builder.Configuration["OpenIddict:Issuer"]
    ?? "https://localhost:7262";

builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        options.UseEntityFrameworkCore()
               .UseDbContext<PlatformDbContext>();
    })
    .AddServer(options =>
    {
        // Pins the issuer in the discovery document to the stable configured URL.
        // Without SetIssuer(), OpenIddict derives it from the incoming request,
        // which varies with Aspire's random port assignment each restart.
        options.SetIssuer(new Uri(issuerUrl));

        // Endpoints — userinfo omitted (not available in OpenIddict 5.4.0)
        options.SetAuthorizationEndpointUris("/connect/authorize")
               .SetTokenEndpointUris("/connect/token")
               .SetEndSessionEndpointUris("/connect/logout")
               .SetIntrospectionEndpointUris("/connect/introspect");

        options.AllowAuthorizationCodeFlow()
               .AllowRefreshTokenFlow()
               .AllowClientCredentialsFlow();

        options.SetAccessTokenLifetime(TimeSpan.FromHours(8))
               .SetRefreshTokenLifetime(TimeSpan.FromDays(14))
               .SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(5));

        options.AddDevelopmentEncryptionCertificate()
               .AddDevelopmentSigningCertificate();

        options.UseAspNetCore()
               .EnableAuthorizationEndpointPassthrough()
               .EnableTokenEndpointPassthrough()
               .EnableEndSessionEndpointPassthrough()
               .EnableStatusCodePagesIntegration();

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

builder.Services.AddHostedService<OpenIddictSeeder>();
builder.Services.AddHostedService<IESEnterprise.Platform.Provisioning.Infrastructure.DevTenantSeeder>();

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseTenantResolution();
app.UseAuthorization();

// OpenIddict passthrough stubs — OpenIddict middleware handles these before the
// delegate executes. The delegate is a safety net that should never be reached.
app.MapGet ("/connect/authorize", (HttpContext _) =>
    Results.BadRequest("OpenIddict passthrough did not intercept this request."));
app.MapPost("/connect/authorize", (HttpContext _) =>
    Results.BadRequest("OpenIddict passthrough did not intercept this request."));
app.MapPost("/connect/token",     (HttpContext _) =>
    Results.BadRequest("OpenIddict passthrough did not intercept this request."));
app.MapGet ("/connect/logout",    (HttpContext _) =>
    Results.BadRequest("OpenIddict passthrough did not intercept this request."));
app.MapPost("/connect/logout",    (HttpContext _) =>
    Results.BadRequest("OpenIddict passthrough did not intercept this request."));

app.Run();

// ── OpenIddict application seeder ─────────────────────────────────────────────
public sealed class OpenIddictSeeder(IServiceProvider serviceProvider) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var manager = scope.ServiceProvider
            .GetRequiredService<IOpenIddictApplicationManager>();

        if (await manager.FindByClientIdAsync("ies-web", cancellationToken) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId     = "ies-web",
                ClientSecret = "WebAppSecret-Change-In-Production",
                DisplayName  = "IES Enterprise Web",
                ClientType   = OpenIddictConstants.ClientTypes.Confidential,
                ConsentType  = OpenIddictConstants.ConsentTypes.Implicit,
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

        if (await manager.FindByClientIdAsync("ies-opsportal", cancellationToken) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId     = "ies-opsportal",
                ClientSecret = "OpsPortalSecret-Change-In-Production",
                DisplayName  = "IES Enterprise Ops Portal",
                ClientType   = OpenIddictConstants.ClientTypes.Confidential,
                ConsentType  = OpenIddictConstants.ConsentTypes.Implicit,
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