using IESEnterprise.Web.Auth;
using IESEnterprise.Web.Services;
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

// MediatR for Web-only handlers (none currently — kept for future Web-local logic)
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

// ── API HttpClient + ApiClient service ────────────────────────────────────────
// All bounded context commands/queries go through the API via HTTP.
// ApiClient wraps all calls — screens inject ApiClient, never IMediator directly.
builder.Services.AddTransient<TenantHeaderHandler>();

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
builder.Services.AddScoped<IESEnterprise.Web.Services.ApiClient>();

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

app.MapGet("/auth/challenge", (HttpContext ctx, string? returnUrl) =>
{
    var props = new Microsoft.AspNetCore.Authentication.AuthenticationProperties
    {
        RedirectUri = string.IsNullOrEmpty(returnUrl) ? "/" : Uri.UnescapeDataString(returnUrl)
    };
    return Results.Challenge(props,
        [OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]);
}).AllowAnonymous().ExcludeFromDescription();

app.MapMethods("/signin-oidc", ["GET", "POST"], async (HttpContext ctx) =>
{
    var result = await ctx.AuthenticateAsync(
        OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreDefaults.AuthenticationScheme);

    if (!result.Succeeded)
        return Results.Redirect("/login");

    var identity = new System.Security.Claims.ClaimsIdentity(
        result.Principal!.Claims,
        Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddict.Abstractions.OpenIddictConstants.Claims.Name,
        System.Security.Claims.ClaimTypes.Role);

    var principal = new System.Security.Claims.ClaimsPrincipal(identity);

    await ctx.SignInAsync(
        Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme,
        principal,
        new Microsoft.AspNetCore.Authentication.AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        });

    var returnUrl = result.Properties?.RedirectUri ?? "/";
    return Results.Redirect(returnUrl);
}).AllowAnonymous().ExcludeFromDescription();

app.MapRazorComponents<IESEnterprise.Web.Components.Shared.App>()
    .AddInteractiveServerRenderMode();

app.Run();