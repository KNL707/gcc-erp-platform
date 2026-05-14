using IESEnterprise.OpsPortal.Auth;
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

app.MapRazorComponents<IESEnterprise.OpsPortal.Components.Shared.App>()
    .AddInteractiveServerRenderMode();

app.Run();