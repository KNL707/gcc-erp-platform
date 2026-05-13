using IESEnterprise.OpsPortal.Auth;
using Microsoft.AspNetCore.Authentication.Cookies;
using OpenIddict.Client.AspNetCore;
using Radzen;

var builder = WebApplication.CreateBuilder(args);

// ── Aspire service defaults ───────────────────────────────────────────────────
builder.AddServiceDefaults();

// ── Blazor Server ─────────────────────────────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// ── Radzen UI services ────────────────────────────────────────────────────────
builder.Services.AddRadzenComponents();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<DialogService>();
builder.Services.AddScoped<TooltipService>();
builder.Services.AddScoped<ContextMenuService>();

// ── MediatR ───────────────────────────────────────────────────────────────────
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

// ── Authentication — Cookie + OpenIddict OIDC client ─────────────────────────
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
// HTTP preferred for inter-service OIDC discovery — avoids SSL trust failures in dev.
// OpsPortal does NOT use Aspire service discovery for the API (no WithReference(api))
// so we fall back to the hardcoded appsettings value or the known API port.
var apiBaseUrl =
    builder.Configuration["services__api__http__0"]     // Aspire service discovery (if wired)
    ?? builder.Configuration["services__api__https__0"]
    ?? builder.Configuration["OpenIddict:Client:Issuer"] // appsettings.json fallback
    ?? "http://localhost:5193";                          // last resort

var opsHttpsPort = builder.Configuration["ASPNETCORE_HTTPS_PORT"] ?? "7016";
var opsBaseUrl = $"https://localhost:{opsHttpsPort}";

builder.Services.AddOpenIddict()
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

        //options.UseSystemNetHttp()
        //       .SetHttpClientName("openiddict-ops");
        // FIX: SetHttpClientName() does not exist on OpenIddictClientSystemNetHttpBuilder.
        // Use ConfigureHttpClientHandler() directly — same pattern as Web project.
        options.UseSystemNetHttp()
               .ConfigureHttpClientHandler(handler =>
               {
                   // Accept dev self-signed cert from API — remove in production
                   handler.ServerCertificateCustomValidationCallback =
                       HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
               });

        options.AddRegistration(new OpenIddict.Client.OpenIddictClientRegistration
        {
            Issuer = new Uri(apiBaseUrl, UriKind.Absolute),
            ClientId = builder.Configuration["OpenIddict:Client:ClientId"] ?? "ies-opsportal",
            ClientSecret = builder.Configuration["OpenIddict:Client:ClientSecret"] ?? "OpsPortalSecret-Change-In-Production",
            Scopes = { "openid", "profile", "email", "roles", "offline_access" },
            RedirectUri = new Uri($"{opsBaseUrl}/signin-oidc", UriKind.Absolute),
            PostLogoutRedirectUri = new Uri($"{opsBaseUrl}/signout-callback-oidc", UriKind.Absolute),
        });
    });

// Dev-only SSL bypass for OpenIddict discovery HttpClient
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddHttpClient("openiddict-ops")
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        });
}

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<ICurrentUserContext, BlazorCurrentUserContext>();
builder.Services.AddHttpContextAccessor();

// ── Build ─────────────────────────────────────────────────────────────────────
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

app.MapGet("/signin-oidc", () => Results.Challenge(
    new Microsoft.AspNetCore.Authentication.AuthenticationProperties { RedirectUri = "/" },
    [OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]))
    .ExcludeFromDescription();

app.MapGet("/signout-callback-oidc", () => Results.SignOut(
    new Microsoft.AspNetCore.Authentication.AuthenticationProperties { RedirectUri = "/login" },
    [CookieAuthenticationDefaults.AuthenticationScheme]))
    .ExcludeFromDescription();

// App.razor is at Components/Shared/App.razor
// Confirmed from solution explorer screenshot
app.MapRazorComponents<IESEnterprise.OpsPortal.Components.Shared.App>()
    .AddInteractiveServerRenderMode();

app.Run();