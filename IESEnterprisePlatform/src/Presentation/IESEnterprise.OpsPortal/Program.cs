using IESEnterprise.OpsPortal.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using OpenIddict.Client.AspNetCore;
using Radzen;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddRadzenComponents();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<DialogService>();
builder.Services.AddScoped<TooltipService>();
builder.Services.AddScoped<ContextMenuService>();
builder.Services.AddScoped<ThemeService>();

builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = OpenIddictClientAspNetCoreDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.LoginPath = "/login";
    options.LogoutPath = "/logout";
    options.AccessDeniedPath = "/access-denied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// ── OpenIddict OIDC client ────────────────────────────────────────────────────
// Issuer must be a stable HTTPS URL matching SetIssuer() on the API exactly.
//
// We do NOT use services__api__https__0 here. Aspire's ResolvingHttpDelegatingHandler
// intercepts OpenIddict's internal HttpClient and corrupts the HTTPS URI, causing
// "ResponseEnded" (plain HTTP sent to an HTTPS port). The ServiceDefaults
// OpenIddictSslBypassHandlerFilter removes the Aspire discovery handler from
// OpenIddict's HttpClient pipeline, but the Issuer URI must still be a direct
// stable URL — not an Aspire-resolved one — so OpenIddict can reach it without
// going through service discovery at all.
//
// Set in appsettings.Development.json:
//   "OpenIddict": { "Client": { "Issuer": "https://localhost:7262" } }
// Port 7262 must match the API's applicationUrl in launchSettings.json.
var apiIssuer =
    builder.Configuration["OpenIddict:Client:Issuer"]
    ?? "https://localhost:7262";

var opsHttpsPort = builder.Configuration["ASPNETCORE_HTTPS_PORT"] ?? "7016";
var opsBaseUrl = $"https://localhost:{opsHttpsPort}";

builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        // OpsPortal doesn't use EF for token storage, but Core services are still
        // required for certain OpenIddict Client operations even with DisableTokenStorage()
    })
    .AddClient(options =>
    {
        options.AllowAuthorizationCodeFlow()
               .AllowRefreshTokenFlow()
               .DisableTokenStorage();

        options.AddDevelopmentEncryptionCertificate()
               .AddDevelopmentSigningCertificate();

        options.UseAspNetCore()
               .EnableRedirectionEndpointPassthrough()
               .EnablePostLogoutRedirectionEndpointPassthrough()
               .EnableStatusCodePagesIntegration();

        // SSL bypass applied by OpenIddictSslBypassHandlerFilter in ServiceDefaults.
        // ConfigureHttpClientHandler here is a belt-and-suspenders backup.
        options.UseSystemNetHttp()
               .ConfigureHttpClientHandler(handler =>
               {
                   if (builder.Environment.IsDevelopment())
                       handler.ServerCertificateCustomValidationCallback =
                           HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
               });

        options.AddRegistration(new OpenIddict.Client.OpenIddictClientRegistration
        {
            Issuer = new Uri(apiIssuer, UriKind.Absolute),
            ClientId = builder.Configuration["OpenIddict:Client:ClientId"] ?? "ies-opsportal",
            ClientSecret = builder.Configuration["OpenIddict:Client:ClientSecret"] ?? "OpsPortalSecret-Change-In-Production",
            Scopes = { "openid", "profile", "email", "roles", "offline_access" },
            RedirectUri = new Uri($"{opsBaseUrl}/signin-oidc", UriKind.Absolute),
            PostLogoutRedirectUri = new Uri($"{opsBaseUrl}/signout-callback-oidc", UriKind.Absolute),
        });
    });

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<ICurrentUserContext, BlazorCurrentUserContext>();
builder.Services.AddHttpContextAccessor();

builder.Services.AddHttpClient("api", (serviceProvider, client) =>
{
    var config = serviceProvider.GetRequiredService<IConfiguration>();
    var url =
        config["services__api__https__0"]
        ?? config["services__api__http__0"]
        ?? "https://localhost:7262";
    client.BaseAddress = new Uri(url);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    ServerCertificateCustomValidationCallback =
        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
});
builder.Services.AddScoped<IESEnterprise.OpsPortal.Services.OpsApiClient>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapDefaultEndpoints();

// OpenIddict handles /signin-oidc automatically via EnableRedirectionEndpointPassthrough.
// This delegate is a safety net — it should never execute under normal operation.
// Returning a redirect here prevents an infinite challenge loop if passthrough fails.


// /auth/challenge — triggers the OpenIddict OIDC challenge from a proper HTTP context.
// Blazor components cannot call ChallengeAsync directly (SignalR circuit, not HTTP).
// This minimal-API endpoint is the bridge: Login.razor navigates here with forceLoad:true,
// which creates a real HTTP request, and we issue the challenge with the correct returnUrl.
app.MapGet("/auth/challenge", (HttpContext ctx, string? returnUrl) =>
{
    var props = new Microsoft.AspNetCore.Authentication.AuthenticationProperties
    {
        RedirectUri = string.IsNullOrEmpty(returnUrl) ? "/" : Uri.UnescapeDataString(returnUrl)
    };
    return Results.Challenge(props,
        [OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]);
}).AllowAnonymous().ExcludeFromDescription();


// /signin-oidc POST + GET — OpenIddict callback endpoint.
// EnableRedirectionEndpointPassthrough intercepts this request, validates the
// authorization code, and makes the authenticated principal available via
// AuthenticateAsync(OpenIddictClientAspNetCoreDefaults.AuthenticationScheme).
// We then explicitly sign the principal into the cookie scheme so Blazor
// Server circuits can read it via IHttpContextAccessor / CascadingAuthState.
// DisableTokenStorage() means OpenIddict won't persist tokens itself — the
// cookie is our only persistence mechanism for the Blazor session.
app.MapMethods("/signin-oidc", ["GET", "POST"], async (HttpContext ctx) =>
{
    // OpenIddict passthrough has already validated the code and built the principal.
    // Retrieve it from the OpenIddict authentication result.
    var result = await ctx.AuthenticateAsync(
        OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreDefaults.AuthenticationScheme);

    if (!result.Succeeded)
    {
        // Passthrough didn't intercept — redirect to login
        return Results.Redirect("/login");
    }

    // Build a cookie identity from the OpenIddict principal
    var identity = new System.Security.Claims.ClaimsIdentity(
        result.Principal!.Claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddict.Abstractions.OpenIddictConstants.Claims.Name,
        System.Security.Claims.ClaimTypes.Role);

    // ── Copy access_token from OIDC token response into the cookie principal ──
    // With DisableTokenStorage(), the access_token is not automatically stored.
    // OpenIddict still provides it in result.Properties["access_token"] from the 
    // token endpoint response before moving to the next handler.
    // We extract it and add it as a claim so it survives in the cookie
    // and is readable by BlazorCurrentUserContext.
    var accessToken =
        // Primary: check Properties (most common when DisableTokenStorage is used)
        result.Properties?.GetTokenValue("access_token")
        // Fallback: try standard claim
        ?? result.Principal?.FindFirst("access_token")?.Value
        // Last resort: try the standard bearer scheme
        ?? result.Principal?.FindFirst(System.Security.Claims.ClaimTypes.Authentication)?.Value;

    var signinLog = ctx.RequestServices.GetRequiredService<ILoggerFactory>()
                       .CreateLogger("SigninOidc");
    signinLog.LogInformation(
        "/signin-oidc: access_token {Status} (len={Len})",
        string.IsNullOrWhiteSpace(accessToken) ? "MISSING" : "OK",
        accessToken?.Length ?? 0);

    if (!string.IsNullOrWhiteSpace(accessToken))
        identity.AddClaim(
            new System.Security.Claims.Claim("urn:oidc:access_token", accessToken));

    var principal = new System.Security.Claims.ClaimsPrincipal(identity);

    // Persist to the cookie so Blazor Server circuits see the authenticated user
    await ctx.SignInAsync(
        Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme,
        principal,
        new Microsoft.AspNetCore.Authentication.AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        });

    // Redirect to the originally requested URL (carried in OpenIddict state)
    var returnUrl = result.Properties?.RedirectUri ?? "/";
    return Results.Redirect(returnUrl);
}).AllowAnonymous().ExcludeFromDescription();

app.MapRazorComponents<IESEnterprise.OpsPortal.Components.Shared.App>()
    .AddInteractiveServerRenderMode();

app.Run();