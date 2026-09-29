using IESEnterprise.Platform.AiFramework.Services.Ai;   
using IESEnterprise.Web.Auth;
using IESEnterprise.Web.Components;
using IESEnterprise.Web.Components.Shared;
using IESEnterprise.Web.Services;
using IESEnterprise.Web.Services.Ai;
using IESEnterprise.Reporting;
using IESEnterprise.Reporting.Dummy;
using IESEnterprise.Reporting.Infrastructure;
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
//builder.Services.AddScoped<IAiCompletionService, ClaudeCompletionService>(); key change: Ollama is now the default completion service for local dev, no API key needed.
builder.Services.AddScoped<IAiCompletionService, OllamaCompletionService>();
builder.Services.AddScoped<AiAssistOrchestrator>();
builder.Services.AddScoped<IAiWriteConfirmationService, RadzenDialogWriteConfirmationService>();
builder.Services.AddScoped<GlobalAssistantBridge>();
// ── AI Feature Framework (Session F1) — additive only, nothing above this
//    block was changed. AiAssistOrchestrator's own registration (above)
//    and its streaming chat behaviour are completely untouched.
//
//    UPDATE (Session F2): IAiCallAuditSink is now registered below, so
//    AiProviderFallbackChain resolves cleanly via DI. However,
//    AiCallAuditSink.RecordAsync itself still throws NotImplementedException
//    when actually CALLED — it depends on a new ApiClient method and a new
//    Api endpoint that were not available when F2 ran (see the file-level
//    comment in AiCallAuditSink.cs for exactly what's needed to finish it).
//    Any concrete IAiFeature<,> (Track A/W/AG) wired up before that lands
//    will get a clean DI graph but a runtime exception the first time it
//    tries to write an audit entry — that exception is caught inside
//    AiCallAuditSink itself and logged, NOT rethrown to the caller, so the
//    underlying AI feature call still succeeds; only its audit trail is
//    missing until the real wiring lands.
//
//    Provider count today: exactly ONE (OllamaCompletionService, see the
//    registration above). ClaudeCompletionService stays commented out —
//    this session does not re-enable it. AiProviderFallbackChain is written
//    to support N providers, so re-enabling Claude later is a pure
//    DI-registration change with no code changes needed in the chain itself.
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
    // Single, honest timeout for the whole operation. Confirmed live this
    // session: a realistic subject+HTML email generation under qwen3.5:9b
    // (partial CPU/GPU offload on an 8GB card) took 236.7s — 7 minutes
    // gives comfortable headroom above that without leaving a slow request
    // to hang indefinitely.
    //
    // Deliberately NO retry here. The two previous AddTimeout calls
    // (3 min outer, 10 min inner) meant the OUTER 3-minute timeout was
    // silently capping every attempt at exactly 180s — matching every
    // "Execution Time: 180015ms" failure seen in the logs — while the
    // 10-minute inner timeout never got a chance to matter. Retrying a
    // slow-but-working LLM generation doesn't fix anything either: the
    // model isn't failing, it's just taking real time to generate real
    // output, so a retry just re-runs the same wait a second time instead
    // of recovering from an actual transient fault.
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
//.AddStandardResilienceHandler();
.AddStandardResilienceHandler(options =>
{
        // Default ~10s attempt / ~30s total is fine for ordinary CRUD calls,
        // but AI Workflow draft creation (POST /api/ai/workflows) blocks on a
        // real Ollama generation server-side — confirmed up to ~4 minutes in
        // this project's own history (v16 §10.3). Widen specifically so that
        // long-running AI calls don't get killed client-side before Api's own
        // 7-minute Ollama budget even has a chance to matter.
    options.AttemptTimeout.Timeout = TimeSpan.FromMinutes(8);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(8);
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(17); // must be >= 2x AttemptTimeout, per Polly's own constraint
    options.Retry.MaxRetryAttempts = 1;
    options.Retry.Delay = TimeSpan.FromSeconds(5);
});

builder.Services.AddScoped<ApiClient>();



// ── Cookie + OpenIddict Client authentication ─────────────────────────────────
//
// Session 5 migration — Web no longer performs a same-origin password-grant
// POST to the Api. It now redirects unauthenticated users to the Api's real
// OAuth authorization endpoint (/connect/authorize) via OpenIddict.Client.
// The Api owns the entire login decision from here — including, per Session 5,
// whether to challenge a tenant's external OIDC IdP or show its own local
// SHA256 password form. Web only ever sees the final callback with tokens.
//
// This is what makes SSO possible at all: a same-origin form POST (the old
// Flow A) has no redirect step to interpose a federation challenge into.
//
// FIX carried over from the old flow — IsPersistent = false, OnValidatePrincipal
// rejects cookies issued before this server process started. Same reasoning as
// before: prevents a stale dev cookie from bypassing login after a restart.
var serverStartTime = DateTimeOffset.UtcNow;

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    // The key change: an unauthenticated [Authorize] challenge now triggers
    // the OpenIddict Client handler instead of a local login page redirect.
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

// OpenIddict Client — this is Web acting as a client OF THE API (first-party,
// statically registered "ies-web" application — already seeded by Api's
// OpenIddictSeeder). This is separate from, and unaffected by, the still-open
// question of how the Api itself challenges a TENANT's external IdP.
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
        //Tells OpenIddict not to look for a database to store tokens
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

// ── GET/POST /signin-oidc — Authorization Code callback ──────────────────────
// The Api has already made the entire login decision (local SHA256 or external
// SSO challenge) by the time control reaches here. This endpoint only has to
// finish the handshake and translate the result into Web's own session cookie.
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

    // Carry the access token forward for ApiClient's bearer-token calls —
    // same purpose as the old "urn:oidc:access_token" claim, now sourced from
    // the token response instead of a manually decoded id_token.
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

// ── GET /login-challenge — entry point RedirectToLogin.razor navigates to ────
// Blazor Server's SignalR circuit cannot itself issue an HTTP redirect, so the
// existing pattern (rule 5.23) does a real browser navigation (forceLoad) to a
// plain endpoint outside the circuit, which is what actually triggers the
// OpenIddict Client challenge to the Api.
app.MapGet("/login-challenge", (HttpContext ctx, string? returnUrl) =>
    Results.Challenge(
        new AuthenticationProperties { RedirectUri = string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl },
        [OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]))
    .AllowAnonymous();

// ── GET /account/login-failed — terminal error page (no local login form here anymore) ──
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

// ── GET /account/logout ───────────────────────────────────────────────────────
app.MapGet("/account/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.SignOut(
        new AuthenticationProperties { RedirectUri = "/" },
        [OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]);
}).AllowAnonymous();

// ── GET/POST /signout-callback-oidc ───────────────────────────────────────────
app.MapMethods("/signout-callback-oidc", ["GET", "POST"], () => Results.Redirect("/"))
    .AllowAnonymous();

// ── Blazor Server ─────────────────────────────────────────────────────────────
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
