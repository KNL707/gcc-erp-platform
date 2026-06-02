using IESEnterprise.Web.Auth;
using IESEnterprise.Web.Components.Shared;
using IESEnterprise.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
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

builder.Services.AddScoped<DialogService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<TooltipService>();
builder.Services.AddScoped<ContextMenuService>();

builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssemblyContaining<BearerTokenAccessor>());

// ── Circuit-scoped auth accessors ─────────────────────────────────────────────
// Populated in BlazorCurrentUserContext.InitialiseAsync() before any API call.
builder.Services.AddScoped<TenantSlugAccessor>();
builder.Services.AddScoped<BearerTokenAccessor>();
builder.Services.AddScoped<ICurrentUserContext>(sp =>
    new BlazorCurrentUserContext(
        sp.GetRequiredService<AuthenticationStateProvider>(),
        sp.GetRequiredService<TenantSlugAccessor>(),
        sp.GetRequiredService<BearerTokenAccessor>()));

// ── API HttpClient ────────────────────────────────────────────────────────────
// Aspire injects services__api__https__0. appsettings.Development.json provides
// the same key as a dev fallback. Never hardcode here per rule 5.17.
builder.Services.AddHttpClient("api", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var url =
        config["services__api__https__0"]
        ?? config["services__api__http__0"]
        ?? "https://localhost:7262";
    sp.GetRequiredService<ILoggerFactory>()
      .CreateLogger("ApiClient")
      .LogInformation(">>> API BASE URL: {Url}", url);
    client.BaseAddress = new Uri(url);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    ServerCertificateCustomValidationCallback =
        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
    AllowAutoRedirect = false   // surface 302 as exception, never follow to login page
});

builder.Services.AddScoped<ApiClient>();

// ── Authentication — Cookie only ──────────────────────────────────────────────
// The Web app does NOT use OpenIddict client (no OIDC code flow).
// Instead: user submits credentials on /account/login → Web POSTs them to
// the API's /connect/token (resource owner password grant) → receives JWT →
// stores JWT as a cookie claim → ApiClient attaches it as Bearer on every request.
//
// This avoids the need for AddCore()/EF store on the Web side and keeps the
// auth flow simple: one POST, one JWT, stored in cookie.
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.LoginPath = "/account/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/access-denied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = ctx =>
    {
        // Blazor circuit requests must never get a 302 — return 401 so the
        // component can handle it rather than the browser following a redirect.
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
app.UseAuthentication();   // ← must be before UseAuthorization and UseAntiforgery
app.UseAuthorization();
app.UseAntiforgery();

app.MapDefaultEndpoints();
app.MapRazorPages();

// ── GET /account/login ────────────────────────────────────────────────────────
app.MapGet("/account/login", (HttpContext ctx) =>
{
    // Already authenticated — go home
    if (ctx.User.Identity?.IsAuthenticated == true)
        return Results.Redirect("/");

    var error = ctx.Request.Query["error"].ToString();
    var errorHtml = string.IsNullOrEmpty(error)
        ? string.Empty
        : "<p class=\"error\">" + System.Net.WebUtility.HtmlEncode(error) + "</p>";

    return Results.Content(BuildLoginHtml(errorHtml), "text/html");
}).AllowAnonymous();

// ── POST /account/login ───────────────────────────────────────────────────────
// Calls the API's /connect/token endpoint with the resource owner password grant.
// The API validates credentials against security.Users and returns a JWT.
// We decode the JWT claims and store them (including the raw token) in the cookie
// so BlazorCurrentUserContext can read them and BearerTokenAccessor can forward them.
app.MapPost("/account/login", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var password = form["password"].ToString();

    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Email and password are required."));

    // ── Call API token endpoint ───────────────────────────────────────────────
    var config = ctx.RequestServices.GetRequiredService<IConfiguration>();
    var apiBase =
        config["services__api__https__0"]
        ?? config["services__api__http__0"]
        ?? "https://localhost:7262";

    using var httpClient = new HttpClient(new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback =
            HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
    });
    httpClient.BaseAddress = new Uri(apiBase);

    var tokenRequest = new FormUrlEncodedContent(new Dictionary<string, string>
    {
        ["grant_type"] = "password",
        ["username"] = email,
        ["password"] = password,
        ["scope"] = "openid profile email roles",
        ["client_id"] = "ies-web",
        ["client_secret"] = config["OpenIddict:Client:ClientSecret"]
                         ?? "WebAppSecret-Change-In-Production",
    });

    HttpResponseMessage tokenResponse;
    try
    {
        tokenResponse = await httpClient.PostAsync("/connect/token", tokenRequest);
    }
    catch
    {
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Could not reach the authentication server. Try again."));
    }

    if (!tokenResponse.IsSuccessStatusCode)
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Invalid email or password."));

    var tokenJson = await tokenResponse.Content.ReadFromJsonAsync<TokenResponse>();
    if (tokenJson?.AccessToken is null)
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Authentication failed — no token received."));

    // ── Decode JWT claims ─────────────────────────────────────────────────────
    // Parse the JWT payload to extract the custom claims we set on the API side.
    var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(tokenJson.AccessToken);
    var tenantId = jwt.Claims.FirstOrDefault(c => c.Type == "tenant_id")?.Value ?? string.Empty;
    var tenantSlug = jwt.Claims.FirstOrDefault(c => c.Type == "tenant_slug")?.Value ?? string.Empty;
    var buId = jwt.Claims.FirstOrDefault(c => c.Type == "bu_id")?.Value ?? string.Empty;
    var sub = jwt.Claims.FirstOrDefault(c => c.Type == "sub")?.Value ?? string.Empty;
    var name = jwt.Claims.FirstOrDefault(c => c.Type == "name")?.Value ?? email;
    var userEmail = jwt.Claims.FirstOrDefault(c => c.Type == "email")?.Value ?? email;

    // ── Build cookie identity with all required claims ────────────────────────
    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, sub),
        new("sub",          sub),
        new(ClaimTypes.Name, name),
        new(ClaimTypes.Email, userEmail),
        new("tenant_id",   tenantId),
        new("tenant_slug", tenantSlug),
        new("bu_id",       buId),
        new("access_token", tokenJson.AccessToken),   // ← BearerTokenAccessor reads this
    };

    // Copy role claims from JWT
    foreach (var roleClaim in jwt.Claims.Where(c => c.Type is "role" or ClaimTypes.Role))
        claims.Add(new Claim(ClaimTypes.Role, roleClaim.Value));

    var identity = new ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        ClaimTypes.Name,
        ClaimTypes.Role);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        });

    return Results.Redirect("/");
})
.DisableAntiforgery()
.AllowAnonymous();

// ── GET /account/logout ───────────────────────────────────────────────────────
app.MapGet("/account/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/account/login");
}).AllowAnonymous();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

// ── BuildLoginHtml ─────────────────────────────────────────────────────────────
static string BuildLoginHtml(string errorHtml)
{
    const string css =
        "*, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }" +
        "body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif;" +
        "  background: #0f1117; color: #e2e8f0; display: flex; align-items: center;" +
        "  justify-content: center; min-height: 100vh; }" +
        ".card { background: #1a1d27; border: 1px solid #2d3148; border-radius: 12px;" +
        "  padding: 40px 36px; width: 100%; max-width: 400px; }" +
        ".logo { font-size: 22px; font-weight: 700; color: #6366f1; margin-bottom: 8px; }" +
        ".subtitle { font-size: 13px; color: #64748b; margin-bottom: 28px; }" +
        "label { display: block; font-size: 13px; color: #94a3b8; margin-bottom: 6px; }" +
        "input[type=email], input[type=password] { display: block; width: 100%;" +
        "  background: #0f1117; border: 1px solid #2d3148; border-radius: 8px;" +
        "  padding: 10px 14px; font-size: 14px; color: #e2e8f0; margin-bottom: 18px;" +
        "  outline: none; transition: border-color .15s; }" +
        "input[type=email]:focus, input[type=password]:focus { border-color: #6366f1; }" +
        "button { width: 100%; background: #6366f1; color: #fff; border: none;" +
        "  border-radius: 8px; padding: 11px; font-size: 14px; font-weight: 600;" +
        "  cursor: pointer; transition: background .15s; }" +
        "button:hover { background: #4f52c9; }" +
        ".error { background: #3b1f1f; border: 1px solid #7f1d1d; border-radius: 8px;" +
        "  color: #fca5a5; font-size: 13px; padding: 10px 14px; margin-bottom: 18px; }";

    const string template =
        "<!DOCTYPE html><html lang=\"en\"><head>" +
        "  <meta charset=\"utf-8\"/>" +
        "  <meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>" +
        "  <title>IES Enterprise — Sign In</title>" +
        "  <style>__CSS__</style></head><body>" +
        "  <div class=\"card\">" +
        "    <div class=\"logo\">IES Enterprise</div>" +
        "    <div class=\"subtitle\">Sign in to continue</div>" +
        "    __ERROR__" +
        "    <form method=\"post\" action=\"/account/login\">" +
        "      <label for=\"email\">Email address</label>" +
        "      <input id=\"email\" name=\"email\" type=\"email\"" +
        "             autocomplete=\"email\" required autofocus placeholder=\"you@company.com\"/>" +
        "      <label for=\"password\">Password</label>" +
        "      <input id=\"password\" name=\"password\" type=\"password\"" +
        "             autocomplete=\"current-password\" required placeholder=\"••••••••\"/>" +
        "      <button type=\"submit\">Sign in</button>" +
        "    </form>" +
        "  </div></body></html>";

    return template.Replace("__CSS__", css).Replace("__ERROR__", errorHtml);
}
// ── Token response DTO ────────────────────────────────────────────────────────
file sealed record TokenResponse(
    [property: System.Text.Json.Serialization.JsonPropertyName("access_token")]
    string? AccessToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("token_type")]
    string? TokenType,
    [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")]
    int ExpiresIn);

