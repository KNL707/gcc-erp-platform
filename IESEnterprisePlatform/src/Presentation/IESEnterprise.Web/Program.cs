using IESEnterprise.Platform.AiFramework.Services.Ai;   
using IESEnterprise.Web.Auth;
using IESEnterprise.Web.Components;
using IESEnterprise.Web.Components.Shared;
using IESEnterprise.Web.Services;
using IESEnterprise.Web.Services.Ai;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using OpenIddict.Client;
using OpenIddict.Client.AspNetCore;
using Polly;
using Radzen;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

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
builder.Services.AddHttpClient("ollama", c =>
{
    c.BaseAddress = new Uri("http://localhost:11434");
    c.Timeout = TimeSpan.FromMinutes(10);
})
#pragma warning disable EXTEXP0001 
#pragma warning restore EXTEXP0001
.AddResilienceHandler("ollama-isolated-pipeline", pipelineBuilder =>
{
    pipelineBuilder.AddTimeout(TimeSpan.FromMinutes(7));
});



// ── API HttpClient ────────────────────────────────────────────────────────────
var apiBaseUrl =
    builder.Configuration["services__api__https__0"]
    ?? builder.Configuration["services__api__http__0"]
    ?? "https://localhost:7262";

builder.Services.AddHttpClient("api", (sp, client) =>
{
    sp.GetRequiredService<ILoggerFactory>()
      .CreateLogger("ApiClient")
      .LogInformation(">>> API BASE URL: {Url}", apiBaseUrl);

    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromMinutes(8.5);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    ServerCertificateCustomValidationCallback =
        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
    AllowAutoRedirect = false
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
// RPT-D — report client reuses the named "api" HttpClient
builder.Services.AddScoped(sp => new ReportApiClient(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("api"),
    sp.GetRequiredService<TenantSlugAccessor>(),
    sp.GetRequiredService<BearerTokenAccessor>()));

builder.Services.AddScoped<ApiClient>();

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

builder.Services.AddOpenIddict()
    .AddClient(options =>
    {
        options.AllowAuthorizationCodeFlow();

        options.AddDevelopmentEncryptionCertificate()
               .AddDevelopmentSigningCertificate();

        options.UseAspNetCore()
               .EnableRedirectionEndpointPassthrough()
               .EnablePostLogoutRedirectionEndpointPassthrough()
               .EnableStatusCodePagesIntegration();

        options.UseSystemNetHttp()
               .SetProductInformation("IESEnterprise.Web", "1.0.0");
        options.DisableTokenStorage();
        options.AddRegistration(new OpenIddictClientRegistration
        {
            Issuer = new Uri(apiBaseUrl.TrimEnd('/') + "/"),
            ClientId = "ies-web",
            ClientSecret = builder.Configuration["OpenIddict:Client:ClientSecret"]
                         ?? "WebAppSecret-Change-In-Production",
            Scopes = { "profile", "email", "roles", "offline_access" },
            RedirectUri = new Uri("/signin-oidc", UriKind.Relative),
            PostLogoutRedirectUri = new Uri("/signout-callback-oidc", UriKind.Relative),
        });
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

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
