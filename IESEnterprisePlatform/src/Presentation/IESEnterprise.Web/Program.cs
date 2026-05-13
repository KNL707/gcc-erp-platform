using IESEnterprise.Web.Auth;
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
// Aspire injects both HTTP and HTTPS API endpoints via service discovery.
// HTTP is preferred for inter-service OIDC discovery in development to avoid
// SSL certificate trust failures between Aspire-managed services.
// The user-facing redirect URIs remain HTTPS throughout.
var apiBaseUrl =
    builder.Configuration["services__api__http__0"]     // ← HTTP first (inter-service)
    ?? builder.Configuration["services__api__https__0"]
    ?? builder.Configuration["OpenIddict:Client:Issuer"] // ← fallback: plain dotnet run
    ?? "http://localhost:5193";

var webHttpsPort = builder.Configuration["ASPNETCORE_HTTPS_PORT"] ?? "7111";
var webBaseUrl = $"https://localhost:{webHttpsPort}";

builder.Services.AddOpenIddict()
    .AddClient(options =>
    {
        options.AllowAuthorizationCodeFlow()
               .AllowRefreshTokenFlow()
               .DisableTokenStorage(); // Blazor Server uses cookie auth, not token storage

        options.AddDevelopmentEncryptionCertificate()
               .AddDevelopmentSigningCertificate();

        options.UseAspNetCore()
               .EnableRedirectionEndpointPassthrough()
               .EnablePostLogoutRedirectionEndpointPassthrough()
               .EnableStatusCodePagesIntegration();

        options.UseSystemNetHttp();

        options.AddRegistration(new OpenIddict.Client.OpenIddictClientRegistration
        {
            Issuer = new Uri(apiBaseUrl, UriKind.Absolute),
            ClientId = builder.Configuration["OpenIddict:Client:ClientId"] ?? "ies-web",
            ClientSecret = builder.Configuration["OpenIddict:Client:ClientSecret"] ?? "WebAppSecret-Change-In-Production",
            Scopes = { "openid", "profile", "email", "roles", "offline_access" },
            RedirectUri = new Uri($"{webBaseUrl}/signin-oidc", UriKind.Absolute),
            PostLogoutRedirectUri = new Uri($"{webBaseUrl}/signout-callback-oidc", UriKind.Absolute),
        });
    });

// In development, bypass SSL validation for the OpenIddict discovery HttpClient.
// Aspire uses self-signed dev certs that are not trusted for inter-service HTTPS calls.
// This block is strictly gated to Development — never active in production.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddHttpClient("openiddict-web")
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
app.MapRazorComponents<IESEnterprise.Web.Components.Shared.App>()
    .AddInteractiveServerRenderMode();

app.Run();