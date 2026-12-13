using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting;
using IESEnterprise.Reporting.Ops;
using IESEnterprise.Web.Auth;
using IESEnterprise.Web.Components;
using IESEnterprise.Web.Components.Shared;
using IESEnterprise.Web.Services;
using IESEnterprise.Web.Services.Ai;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using OpenIddict.Client;
using OpenIddict.Client.AspNetCore;
using Polly;
using Radzen;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// ── Docker/proxy: Data Protection + forwarded headers ─────────────────────────
// In containers set DataProtection__KeysPath to the shared volume (same path as API).
// Unset in local dev → default per-user key ring.
// ApplicationName MUST match API (IESEnterprisePlatform) when sharing the key ring.
var dpKeysPath = builder.Configuration["DataProtection:KeysPath"]
    ?? builder.Configuration["DP_KEYS_PATH"];
var dp = builder.Services.AddDataProtection()
    .SetApplicationName("IESEnterprisePlatform");
if (!string.IsNullOrWhiteSpace(dpKeysPath))
{
    Directory.CreateDirectory(dpKeysPath);
    dp.PersistKeysToFileSystem(new DirectoryInfo(dpKeysPath));
}

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                       | ForwardedHeaders.XForwardedProto
                       | ForwardedHeaders.XForwardedHost;
    // Proxy (Caddy) lives on the docker network, not a fixed known IP.
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// ── Razor + Radzen ────────────────────────────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddRazorPages();
builder.Services.AddMemoryCache();
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddRadzenComponents();
builder.Services.AddScoped<DialogService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<TooltipService>();
builder.Services.AddScoped<ContextMenuService>();
builder.Services.AddScoped<ThemeService>();

// ── Circuit-scoped auth accessors ─────────────────────────────────────────────
builder.Services.AddScoped<TenantSlugAccessor>();
builder.Services.AddScoped<BearerTokenAccessor>();
builder.Services.AddScoped<ICurrentUserContext>(sp =>
    new BlazorCurrentUserContext(
        sp.GetRequiredService<AuthenticationStateProvider>(),
        sp.GetRequiredService<BearerTokenAccessor>(),
        sp.GetRequiredService<TenantSlugAccessor>()));

builder.Services.AddScoped<IESEnterprise.Web.Services.EnterpriseContext>();
builder.Services.AddScoped<ITenantAiSettingsProvider, ApiBackedTenantAiSettingsProvider>();
builder.Services.AddScoped<ITenantContext, TenantContext>();
// Example — use the actual concrete class or extension method from your API/Infrastructure project
//builder.Services.AddSingleton<ITenantConnectionResolver, TenantConnectionResolver>();

// ── AI Tool Registry ───────────────────────────────────────────────────────────
builder.Services.AddScoped<ActiveBusinessUnitAccessor>();

builder.Services.AddScoped<AiToolRegistry>(sp => new AiToolRegistry(
    sp.GetRequiredService<IHttpClientFactory>(),
    sp.GetRequiredService<BearerTokenAccessor>(),
    sp.GetRequiredService<TenantSlugAccessor>(),
    sp.GetRequiredService<ICurrentUserContext>(),
    sp.GetRequiredService<ActiveBusinessUnitAccessor>()).Build());
builder.Services.AddScoped<IAiCompletionService, OllamaCompletionService>();
builder.Services.AddScoped<AiAssistOrchestrator>();
builder.Services.AddScoped<IAiWriteConfirmationService, RadzenDialogWriteConfirmationService>();
builder.Services.AddScoped<GlobalAssistantBridge>();
builder.Services.AddScoped<AiProviderFallbackChain>();
builder.Services.AddScoped<IAiCallAuditSink, AiCallAuditSink>();
//builder.Services.AddReport<OpsAiAgentActivityDefinition, OpsAiAgentActivityHandler>();
// Ollama endpoint now configurable (Ai:OllamaBaseUrl). In a container, localhost
// is the container itself — point this at the real Ollama host via env var
// Ai__OllamaBaseUrl.
var ollamaBaseUrl = builder.Configuration["Ai:OllamaBaseUrl"] ?? "http://localhost:11434";
builder.Services.AddHttpClient("ollama", c =>
{
    c.BaseAddress = new Uri(ollamaBaseUrl);
    c.Timeout = TimeSpan.FromMinutes(10);
})
#pragma warning disable EXTEXP0001 
    .RemoveAllResilienceHandlers()
#pragma warning restore EXTEXP0001
.AddResilienceHandler("ollama-isolated-pipeline", pipelineBuilder =>
{
    pipelineBuilder.AddTimeout(TimeSpan.FromMinutes(7));
});



// ── API HttpClient ────────────────────────────────────────────────────────────
// Container: set services__api__http__0=http://api:8080 (internal docker URL).
var apiBaseUrl =
    builder.Configuration["services:api:https:0"]
    ?? builder.Configuration["services:api:http:0"]
    ?? builder.Configuration["services__api__https__0"]
    ?? builder.Configuration["services__api__http__0"]
    ?? (builder.Environment.IsDevelopment()
        ? "https://localhost:7262"
        : throw new InvalidOperationException(
            "Api base URL not configured. Set services__api__http__0 (e.g. http://api:8080)."));

// PUBLIC issuer — the URL browsers/OIDC discovery use (e.g. https://client1.example.com).
// Must match OpenIddict:Issuer on the Api. Falls back to apiBaseUrl for local dev/Aspire.
var publicIssuer =
    builder.Configuration["OpenIddict:Issuer"]
    ?? apiBaseUrl;

builder.Services.AddHttpClient("api", (sp, client) =>
{
    sp.GetRequiredService<ILoggerFactory>()
      .CreateLogger("ApiClient")
      .LogInformation(">>> API BASE URL: {Url}", apiBaseUrl);

    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromMinutes(8.5);
})
.ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new HttpClientHandler { AllowAutoRedirect = false };
    // Dev only: accept the self-signed dev cert. Never in production.
    if (builder.Environment.IsDevelopment())
        handler.ServerCertificateCustomValidationCallback =
            HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    return handler;
})
#pragma warning disable EXTEXP0001
    .RemoveAllResilienceHandlers()
#pragma warning restore EXTEXP0001
.AddStandardResilienceHandler(options =>
{
    options.AttemptTimeout.Timeout = TimeSpan.FromMinutes(8);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(8);
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(17);
    options.Retry.MaxRetryAttempts = 1;
    options.Retry.Delay = TimeSpan.FromSeconds(5);
});

// RPT-D — report client reuses the named "api" HttpClient
builder.Services.AddScoped(sp => new ReportApiClient(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("api"),
    sp.GetRequiredService<TenantSlugAccessor>(),
    sp.GetRequiredService<BearerTokenAccessor>()));

builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<CrmFitScoreApi>();

// ── Cookie + OpenIddict Client authentication ─────────────────────────────────
var serverStartTime = DateTimeOffset.UtcNow;

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = OpenIddictClientAspNetCoreDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;

    // NOTE: rejects cookies issued before this process started → every
    // deploy/restart signs all users out. Intentional (stale-cookie rule).
    options.Events.OnValidatePrincipal = ctx =>
    {
        var issued = ctx.Properties.IssuedUtc;
        if (issued is null || issued.Value < serverStartTime)
            ctx.RejectPrincipal();
        return Task.CompletedTask;
    };

    options.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Headers["Accept"].ToString().Contains("application/json") ||
            ctx.Request.Path.StartsWithSegments("/_blazor"))
        {
            ctx.Response.StatusCode = 401;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// Client secret: dev fallback only. Production must supply
// OpenIddict__Client__ClientSecret (must match the secret seeded for "ies-web" on the Api).
var clientSecret = builder.Configuration["OpenIddict:Client:ClientSecret"];
if (string.IsNullOrWhiteSpace(clientSecret))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException(
            "OpenIddict:Client:ClientSecret must be configured outside Development.");
    clientSecret = "WebAppSecret-Change-In-Production";
}

builder.Services.AddOpenIddict()
    .AddClient(options =>
    {
        options.AllowAuthorizationCodeFlow();

        if (builder.Environment.IsDevelopment())
        {
            options.AddDevelopmentEncryptionCertificate()
                   .AddDevelopmentSigningCertificate();
        }
        else
        {
            // Containers: no user cert store. Ephemeral keys are fine for the
            // client (they only protect in-flight state/nonce tokens); an
            // in-flight login during a restart will just need retrying.
            // If you scale web to >1 replica, replace with a shared PFX.
            options.AddEphemeralEncryptionKey()
                   .AddEphemeralSigningKey();
        }

        options.UseAspNetCore()
               .EnableRedirectionEndpointPassthrough()
               .EnablePostLogoutRedirectionEndpointPassthrough()
               .EnableStatusCodePagesIntegration();

        options.UseSystemNetHttp()
               .SetProductInformation("IESEnterprise.Web", "1.0.0");
        options.DisableTokenStorage();
        options.AddRegistration(new OpenIddictClientRegistration
        {
            Issuer = new Uri(publicIssuer.TrimEnd('/') + "/"),
            ClientId = "ies-web",
            ClientSecret = clientSecret,
            Scopes = { "profile", "email", "roles", "offline_access" },
            RedirectUri = new Uri("/signin-oidc", UriKind.Relative),
            PostLogoutRedirectUri = new Uri("/signout-callback-oidc", UriKind.Relative),
        });
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// MUST be first: makes Request.Scheme/Host reflect the public https URL behind Caddy.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// TLS terminates at the reverse proxy in containers (app listens on http :8080).
if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapDefaultEndpoints();
app.MapRazorPages();

app.MapMethods("/signin-oidc", ["GET", "POST"], async (HttpContext ctx) =>
{
    var result = await ctx.AuthenticateAsync(OpenIddictClientAspNetCoreDefaults.AuthenticationScheme);

    if (!result.Succeeded || result.Principal is null)
        return Results.Redirect("/account/login-failed");

    var sourceClaims = result.Principal.Claims.ToList();

    string ClaimVal(params string[] types)
        => sourceClaims.FirstOrDefault(c => types.Contains(c.Type))?.Value ?? string.Empty;

    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, ClaimVal("sub")),
        new("sub",            ClaimVal("sub")),
        new(ClaimTypes.Name,  ClaimVal("name")),
        new("name",           ClaimVal("name")),
        new(ClaimTypes.Email, ClaimVal("email")),
        new("email",          ClaimVal("email")),
        new("tenant_id",      ClaimVal("tenant_id")),
        new("tenant_slug",    ClaimVal("tenant_slug")),
        new("bu_id",          ClaimVal("bu_id")),
        new("allowed_bus",    ClaimVal("allowed_bus")),
        new("permissions",    ClaimVal("permissions")),
        new("theme",          ClaimVal("theme")),
    };

    foreach (var rc in sourceClaims.Where(c => c.Type is "role" or "roles" or ClaimTypes.Role))
        claims.Add(new Claim(ClaimTypes.Role, rc.Value));

    var accessToken = result.Properties?.GetTokenValue(OpenIddictClientAspNetCoreConstants.Tokens.BackchannelAccessToken)
                    ?? result.Properties?.GetTokenValue("access_token");
    if (!string.IsNullOrEmpty(accessToken))
        claims.Add(new Claim("urn:oidc:access_token", accessToken));

    if (string.IsNullOrEmpty(ClaimVal("tenant_id")))
    {
        ctx.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("SignInOidcHandler")
            .LogError("tenant_id absent from callback principal. Claims: {Claims}",
                string.Join(" | ", sourceClaims.Select(c => $"{c.Type}={c.Value}")));

        return Results.Redirect("/account/login-failed?error=" +
            Uri.EscapeDataString("Login error: tenant_id missing from token."));
    }

    var identity = new ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        ClaimTypes.Name,
        ClaimTypes.Role);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        new AuthenticationProperties { IsPersistent = false });

    var returnUrl = result.Properties?.RedirectUri;
    return Results.Redirect(string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl);
});

app.MapGet("/login-challenge", (HttpContext ctx, string? returnUrl) =>
    Results.Challenge(
        new AuthenticationProperties { RedirectUri = string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl },
        [OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]))
    .AllowAnonymous();

app.MapGet("/account/login-failed", (HttpContext ctx) =>
{
    var error = ctx.Request.Query["error"].ToString();
    var message = string.IsNullOrEmpty(error) ? "Sign-in failed. Please try again." : error;
    return Results.Content(
        $"<!DOCTYPE html><html><body style=\"font-family:sans-serif;padding:2rem;\">" +
        $"<h3>Sign-in failed</h3><p>{System.Net.WebUtility.HtmlEncode(message)}</p>" +
        $"<a href=\"/login-challenge\">Try again</a></body></html>",
        "text/html");
}).AllowAnonymous();

app.MapGet("/account/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.SignOut(
        new AuthenticationProperties { RedirectUri = "/" },
        [OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]);
}).AllowAnonymous();

app.MapMethods("/signout-callback-oidc", ["GET", "POST"], () => Results.Redirect("/"))
    .AllowAnonymous();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
