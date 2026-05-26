using IESEnterprise.Api.Endpoints;
using IESEnterprise.CustomerRelationship.Infrastructure.DependencyInjection;
using IESEnterprise.EnterpriseStructure.Infrastructure.Extensions;
using IESEnterprise.CampaignManagement.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using MassTransit;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddMultitenancy();
builder.Services.AddEnterpriseStructure(builder.Configuration);
builder.Services.AddCustomerRelationship(builder.Configuration);
builder.Services.AddCampaignManagement(builder.Configuration);

// ── MassTransit ───────────────────────────────────────────────────────────────
builder.Services.AddMassTransit(x =>
{
    x.UsingRabbitMq((ctx, cfg) =>
    {
        var connectionString = builder.Configuration.GetConnectionString("rabbitmq");
        if (!string.IsNullOrEmpty(connectionString))
            cfg.Host(new Uri(connectionString));
        else
            cfg.Host("localhost", "/", h => { h.Username("guest"); h.Password("guest"); });
        cfg.ConfigureEndpoints(ctx);
    });
});

builder.Services.AddProvisioning(builder.Configuration);
builder.Services.AddMemoryCache();


// ── OpenIddict server ─────────────────────────────────────────────────────────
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
        options.SetIssuer(new Uri(issuerUrl));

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

// ── Cookie auth ───────────────────────────────────────────────────────────────
// Used to hold the user session on the API side between the login form POST
// and the final CompleteAuthorizationAsync SignIn to OpenIddict.
// LoginPath points to our separate login page — NOT /connect/authorize —
// so the cookie middleware never redirects an OIDC endpoint to itself.
// The OnRedirectToLogin guard suppresses cookie challenges on /connect/* paths
// so OpenIddict can handle those challenges directly.
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.LoginPath = "/account/login";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/connect"))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

//builder.Services.AddAuthorization();
builder.Services.AddAuthorization(options =>
{
    // Default policy challenges the cookie scheme — not OpenIddict client scheme.
    // This prevents AuthorizationMiddleware from issuing an OpenIddict client
    // challenge on protected endpoints, which throws InvalidOperationException.
    options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder(
            CookieAuthenticationDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .Build();

    options.FallbackPolicy = null; // No global require-auth — only on explicitly protected endpoints
});
builder.Services.AddOpenApi();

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
app.MapEnterpriseEndpoints();
app.MapProvisioningEndpoints();
app.MapCampaignEndpoints();

// ── GET /connect/authorize — OIDC entry point ─────────────────────────────────
// OpenIddict validates the OIDC parameters (client_id, redirect_uri, etc.) during
// UseAuthentication(). If the user is already authenticated via cookie, we complete
// the authorization immediately. Otherwise we redirect to the separate login page,
// preserving the full OIDC query string as a returnUrl so the flow can resume after
// successful credential verification.
app.MapGet("/connect/authorize", async (HttpContext ctx) =>
{
    var result = await ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    if (result.Succeeded)
        return await CompleteAuthorizationAsync(ctx);

    // Preserve the complete OIDC query string so /account/login can redirect back here
    var returnUrl = "/connect/authorize" + ctx.Request.QueryString.ToString();
    return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
});

// ── GET /account/login — render login form ────────────────────────────────────
// Separate endpoint so the POST body only ever carries credentials.
// The returnUrl hidden field carries the full /connect/authorize?... OIDC URL.
app.MapGet("/account/login", (HttpContext ctx) =>
{
    var returnUrl = ctx.Request.Query["returnUrl"].ToString();
    var error = ctx.Request.Query["error"].ToString();

    var errorHtml = string.IsNullOrEmpty(error)
        ? string.Empty
        : "<p class=\"error\">" + System.Net.WebUtility.HtmlEncode(error) + "</p>";

    var html = BuildLoginHtml(errorHtml, returnUrl);
    return Results.Content(html, "text/html");
});

// ── POST /account/login — validate credentials ────────────────────────────────
// Reads only email + password + returnUrl from the POST body.
// On success: signs the user into the cookie scheme, then redirects to returnUrl
// (which is /connect/authorize?client_id=...&...). That GET hits the handler above,
// finds the cookie, and calls CompleteAuthorizationAsync — clean OIDC flow.
// On failure: redirects back to /account/login with an error query param.
app.MapPost("/account/login", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var password = form["password"].ToString();
    var returnUrl = form["returnUrl"].ToString();

    // Safety check — only allow redirects back to /connect/authorize
    if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/connect/authorize"))
        returnUrl = "/";

    // Phase 1 dev stub — accepts any non-empty credentials.
    // Phase 2: look up SecurityAndAccess.User by email, verify password hash.
    var isValid = !string.IsNullOrWhiteSpace(email)
               && !string.IsNullOrWhiteSpace(password);

    if (!isValid)
    {
        return Results.Redirect(
            "/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl)
            + "&error=" + Uri.EscapeDataString("Invalid email or password."));
    }

    // Build cookie identity.
    // Look up the demo tenant from the store to get its real TenantId so that
    // domain queries receive a valid (non-empty) TenantId.
    // Phase 2: replace with real SecurityAndAccess.User lookup by email.
    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var demoTenant = await tenantStore.FindBySlugAsync("demo", CancellationToken.None);
    var tenantId = demoTenant?.TenantId.Value ?? Guid.Empty;
    var tenantSlug = demoTenant?.Slug ?? "demo";

    var claims = new List<Claim>
    {
        new(OpenIddictConstants.Claims.Subject, Guid.NewGuid().ToString()),
        new(OpenIddictConstants.Claims.Email,   email),
        new(OpenIddictConstants.Claims.Name,    email),
        new("tenant_slug", tenantSlug),
        new("tenant_id",   tenantId.ToString()),
        new("bu_id",       Guid.Empty.ToString()),  // Phase 2: resolve from SecurityAndAccess.UserRoleAssignment
        new(ClaimTypes.Role, "EnterpriseAdministrator"),
    };

    var identity = new ClaimsIdentity(
    claims,
    CookieAuthenticationDefaults.AuthenticationScheme,
    OpenIddictConstants.Claims.Name,
    ClaimTypes.Role);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        new AuthenticationProperties { IsPersistent = false });

    // Redirect back to /connect/authorize — cookie is now set, CompleteAuthorizationAsync
    // will run on the next GET and issue the authorization code to the Blazor app.
    return Results.Redirect(returnUrl);
})
.DisableAntiforgery();

// ── POST /connect/token — authorization code exchange ────────────────────────
app.MapPost("/connect/token", async (HttpContext ctx) =>
{
    var result = await ctx.AuthenticateAsync(
        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

    if (!result.Succeeded)
        return Results.Forbid(
            authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);

    var principal = result.Principal!;

    foreach (var claim in principal.Claims)
    {
        if (!claim.GetDestinations().Any())
            claim.SetDestinations(OpenIddictConstants.Destinations.AccessToken);
    }

    return Results.SignIn(principal,
        authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
});

// ── GET + POST /connect/logout ────────────────────────────────────────────────
// Signs the user out of the cookie scheme, then signals OpenIddict to complete
// the end-session flow (clears the authorization code / token, redirects to
// post_logout_redirect_uri registered on the client application).
app.MapGet("/connect/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.SignOut(
        authenticationSchemes: [
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        ]);
});

app.MapPost("/connect/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.SignOut(
        authenticationSchemes: [
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        ]);
});

app.Run();

// ── CompleteAuthorizationAsync ────────────────────────────────────────────────
// Called when the user is already authenticated (cookie present) and hits
// GET /connect/authorize. Rebuilds a ClaimsIdentity under the OpenIddict scheme
// from the cookie principal and issues the authorization code back to the client.
static async Task<IResult> CompleteAuthorizationAsync(HttpContext ctx)
{
    var cookieResult = await ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);

    if (!cookieResult.Succeeded)
    {
        // Cookie missing or expired — send back to login preserving the OIDC query string
        var returnUrl = "/connect/authorize" + ctx.Request.QueryString.ToString();
        return Results.Redirect(
            "/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
    }

    //var identity = new ClaimsIdentity(
    //    cookieResult.Principal!.Claims,
    //    OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
    //    OpenIddictConstants.Claims.Name,
    //    OpenIddictConstants.Claims.Role);

    var identity = new ClaimsIdentity(
                        cookieResult.Principal!.Claims,
                                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                                OpenIddictConstants.Claims.Name,
                        System.Security.Claims.ClaimTypes.Role);

    foreach (var claim in identity.Claims)
        claim.SetDestinations(
            OpenIddictConstants.Destinations.AccessToken,
            OpenIddictConstants.Destinations.IdentityToken);

    return Results.SignIn(
        new ClaimsPrincipal(identity),
        authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
}

// ── BuildLoginHtml ────────────────────────────────────────────────────────────
// Returns the login form HTML as a plain string — no interpolated string literals
// so CSS braces are never misinterpreted as C# interpolation holes.
// returnUrl is embedded as a hidden field so the POST body carries only credentials
// and the OIDC query string is never mixed into the form action URL.
static string BuildLoginHtml(string errorHtml, string returnUrl)
{
    const string css =
        "*, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }" +
        "body {" +
        "  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif;" +
        "  background: #0f1117;" +
        "  color: #e2e8f0;" +
        "  display: flex;" +
        "  align-items: center;" +
        "  justify-content: center;" +
        "  min-height: 100vh;" +
        "}" +
        ".card {" +
        "  background: #1a1d27;" +
        "  border: 1px solid #2d3148;" +
        "  border-radius: 12px;" +
        "  padding: 40px 36px;" +
        "  width: 100%;" +
        "  max-width: 400px;" +
        "}" +
        ".logo { font-size: 22px; font-weight: 700; color: #6366f1; margin-bottom: 8px; }" +
        ".subtitle { font-size: 13px; color: #64748b; margin-bottom: 28px; }" +
        "label { display: block; font-size: 13px; color: #94a3b8; margin-bottom: 6px; }" +
        "input[type=email], input[type=password] {" +
        "  display: block;" +
        "  width: 100%;" +
        "  background: #0f1117;" +
        "  border: 1px solid #2d3148;" +
        "  border-radius: 8px;" +
        "  padding: 10px 14px;" +
        "  font-size: 14px;" +
        "  color: #e2e8f0;" +
        "  margin-bottom: 18px;" +
        "  outline: none;" +
        "  transition: border-color .15s;" +
        "}" +
        "input[type=email]:focus, input[type=password]:focus { border-color: #6366f1; }" +
        "button {" +
        "  width: 100%;" +
        "  background: #6366f1;" +
        "  color: #fff;" +
        "  border: none;" +
        "  border-radius: 8px;" +
        "  padding: 11px;" +
        "  font-size: 14px;" +
        "  font-weight: 600;" +
        "  cursor: pointer;" +
        "  transition: background .15s;" +
        "}" +
        "button:hover { background: #4f52c9; }" +
        ".error {" +
        "  background: #3b1f1f;" +
        "  border: 1px solid #7f1d1d;" +
        "  border-radius: 8px;" +
        "  color: #fca5a5;" +
        "  font-size: 13px;" +
        "  padding: 10px 14px;" +
        "  margin-bottom: 18px;" +
        "}";

    const string template =
        "<!DOCTYPE html>" +
        "<html lang=\"en\">" +
        "<head>" +
        "  <meta charset=\"utf-8\"/>" +
        "  <meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>" +
        "  <title>IES Enterprise \u2014 Sign In</title>" +
        "  <style>__CSS__</style>" +
        "</head>" +
        "<body>" +
        "  <div class=\"card\">" +
        "    <div class=\"logo\">IES Enterprise</div>" +
        "    <div class=\"subtitle\">Sign in to continue</div>" +
        "    __ERROR__" +
        "    <form method=\"post\" action=\"/account/login\">" +
        "      <input type=\"hidden\" name=\"returnUrl\" value=\"__RETURN_URL__\"/>" +
        "      <label for=\"email\">Email address</label>" +
        "      <input id=\"email\" name=\"email\" type=\"email\"" +
        "             autocomplete=\"email\" required autofocus" +
        "             placeholder=\"you@company.com\"/>" +
        "      <label for=\"password\">Password</label>" +
        "      <input id=\"password\" name=\"password\" type=\"password\"" +
        "             autocomplete=\"current-password\" required" +
        "             placeholder=\"\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\"/>" +
        "      <button type=\"submit\">Sign in</button>" +
        "    </form>" +
        "  </div>" +
        "</body>" +
        "</html>";

    return template
        .Replace("__CSS__", css)
        .Replace("__ERROR__", errorHtml)
        .Replace("__RETURN_URL__", System.Net.WebUtility.HtmlEncode(returnUrl));
}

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