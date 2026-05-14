using IESEnterprise.Web.Auth;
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
// See OpsPortal/Program.cs for full explanation of why we avoid
// services__api__https__0 and use a stable configured HTTPS URL instead.
//
// Set in appsettings.Development.json:
//   "OpenIddict": { "Client": { "Issuer": "https://localhost:7262" } }
var apiIssuer =
    builder.Configuration["OpenIddict:Client:Issuer"]
    ?? "https://localhost:7262";

var webHttpsPort = builder.Configuration["ASPNETCORE_HTTPS_PORT"] ?? "7111";
var webBaseUrl = $"https://localhost:{webHttpsPort}";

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
            ClientId = builder.Configuration["OpenIddict:Client:ClientId"] ?? "ies-web",
            ClientSecret = builder.Configuration["OpenIddict:Client:ClientSecret"] ?? "WebAppSecret-Change-In-Production",
            Scopes = { "openid", "profile", "email", "roles", "offline_access" },
            RedirectUri = new Uri($"{webBaseUrl}/signin-oidc", UriKind.Absolute),
            PostLogoutRedirectUri = new Uri($"{webBaseUrl}/signout-callback-oidc", UriKind.Absolute),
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

app.MapRazorComponents<IESEnterprise.Web.Components.Shared.App>()
    .AddInteractiveServerRenderMode();

app.Run();