using IESEnterprise.Web.Auth;
using IESEnterprise.Web.Components;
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
builder.Services.AddScoped<ThemeService>();

// ── Circuit-scoped auth accessors ─────────────────────────────────────────────
builder.Services.AddScoped<TenantSlugAccessor>();
builder.Services.AddScoped<BearerTokenAccessor>();
builder.Services.AddScoped<ICurrentUserContext>(sp =>
    new BlazorCurrentUserContext(
        sp.GetRequiredService<AuthenticationStateProvider>()));

builder.Services.AddScoped<IESEnterprise.Web.Services.EnterpriseContext>();

// ── API HttpClient ────────────────────────────────────────────────────────────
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
    AllowAutoRedirect = false
})
.AddStandardResilienceHandler();

builder.Services.AddScoped<ApiClient>();

// ── Cookie authentication ─────────────────────────────────────────────────────
//
// Auth flow:
//   1. GET /account/login → plain HTML form
//   2. POST /account/login → resource-owner password grant to API /connect/token
//   3. Decode id_token JWT → copy all claims into cookie principal
//   4. Cookie set → redirect to /
//
// FIX — IsPersistent = false (was true):
//   Persistent cookies survive browser close and are stored on disk.
//   Setting IsPersistent = false makes this a session cookie — it lives in
//   browser memory only and is gone when the browser closes. This is the
//   correct behaviour for a business application login.
//
// FIX — OnValidatePrincipal: reject cookies issued before server startup.
//   Without this, a cookie from a previous server run (same dev cert = still
//   cryptographically valid) bypasses login and loads a stale principal with
//   missing or old claims. This was the root cause of landing on dashboard
//   with "Unknown" without seeing the login screen.
var serverStartTime = DateTimeOffset.UtcNow;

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
    options.SlidingExpiration = false;

    // Reject cookies issued before this server process started.
    // Forces a clean login on every dev restart — no more stale sessions.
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

// ── GET /account/login ────────────────────────────────────────────────────────
app.MapGet("/account/login", (HttpContext ctx) =>
{
    // Already authenticated — skip the login form.
    // OnValidatePrincipal above ensures this is only true for fresh cookies
    // issued in the current server run — stale cookies are rejected before here.
    if (ctx.User.Identity?.IsAuthenticated == true)
        return Results.Redirect("/");

    var error = ctx.Request.Query["error"].ToString();
    var errorHtml = string.IsNullOrEmpty(error)
        ? string.Empty
        : "<p class=\"error\">" + System.Net.WebUtility.HtmlEncode(error) + "</p>";

    return Results.Content(BuildLoginHtml(errorHtml), "text/html");
}).AllowAnonymous();

// ── POST /account/login ───────────────────────────────────────────────────────
app.MapPost("/account/login", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var password = form["password"].ToString();

    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Email and password are required."));

    var config = ctx.RequestServices.GetRequiredService<IConfiguration>();
    var logger = ctx.RequestServices.GetRequiredService<ILoggerFactory>()
                                    .CreateLogger("LoginHandler");
    var apiBase =
        config["services__api__https__0"]
        ?? config["services__api__http__0"]
        ?? "https://localhost:7262";

    // ── POST resource-owner password grant to API /connect/token ──────────────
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
    catch (Exception ex)
    {
        logger.LogError(ex, "LoginHandler: could not reach API at {Base}", apiBase);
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

    // ── Decode id_token JWT ───────────────────────────────────────────────────
    // id_token is a plain signed JWT. Web reads claims from id_token because
    // the access_token may be opaque. All custom claims (tenant_id, bu_id,
    // allowed_bus, role) now have IdentityToken destination set in
    // Api\Program.cs CompleteAuthorizationAsync — so they appear here.
    if (string.IsNullOrEmpty(tokenJson.IdToken))
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Authentication failed — id_token missing from response."));

    var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(tokenJson.IdToken);

    logger.LogInformation("id_token claims: {Claims}",
        string.Join(" | ", jwt.Claims.Select(c => $"{c.Type}={c.Value}")));

    string JwtVal(params string[] types)
    {
        foreach (var t in types)
        {
            var v = jwt.Claims.FirstOrDefault(c => c.Type == t)?.Value;
            if (!string.IsNullOrEmpty(v)) return v;
        }
        return string.Empty;
    }

    var tenantId = JwtVal("tenant_id");
    var tenantSlug = JwtVal("tenant_slug");
    var buId = JwtVal("bu_id");
    var allowedBus = JwtVal("allowed_bus"); // FIX: extract allowed_bus from id_token
    var sub = JwtVal("sub");
    var name = JwtVal("name");
    var userEmail = JwtVal("email");

    if (string.IsNullOrEmpty(tenantId))
    {
        logger.LogError(
            "LoginHandler: tenant_id absent from id_token. " +
            "Verify CompleteAuthorizationAsync adds IdentityToken destination to tenant_id. " +
            "All id_token claims: {Claims}",
            string.Join(" | ", jwt.Claims.Select(c => $"{c.Type}={c.Value}")));

        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Login error: tenant_id missing from token. Check API logs."));
    }

    // ── Build cookie principal ────────────────────────────────────────────────
    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, sub),
        new("sub",             sub),
        new(ClaimTypes.Name,   name),           // read by BlazorCurrentUserContext.DisplayName
        new("name",            name),           // fallback for OpenIddict claim type readers
        new(ClaimTypes.Email,  userEmail),
        new("email",           userEmail),
        new("tenant_id",       tenantId),
        new("tenant_slug",     tenantSlug),
        new("bu_id",           buId),
        new("allowed_bus",     allowedBus),     // FIX: was missing — needed for AllowedBusinessUnitIds
        new("urn:oidc:access_token", tokenJson.AccessToken),
    };

    // Copy role claims from id_token
    foreach (var rc in jwt.Claims.Where(c =>
        c.Type is "role" or "roles" or ClaimTypes.Role))
        claims.Add(new Claim(ClaimTypes.Role, rc.Value));

    var identity = new ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        ClaimTypes.Name,
        ClaimTypes.Role);

    // FIX: IsPersistent = false — session cookie only, gone on browser close.
    // Was IsPersistent = true which wrote to disk and survived DevTools clearing.
    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        new AuthenticationProperties
        {
            IsPersistent = false,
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

// ── Blazor Server ─────────────────────────────────────────────────────────────
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

// ── BuildLoginHtml ────────────────────────────────────────────────────────────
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
        "  <title>IES Enterprise \u2014 Sign In</title>" +
        "  <style>__CSS__</style></head><body>" +
        "  <div class=\"card\">" +
        "    <div class=\"logo\">IES Enterprise</div>" +
        "    <div class=\"subtitle\">Sign in to continue</div>" +
        "    __ERROR__" +
        "    <form method=\"post\" action=\"/account/login\">" +
        "      <label for=\"email\">Email address</label>" +
        "      <input id=\"email\" name=\"email\" type=\"email\"" +
        "             autocomplete=\"email\" required autofocus" +
        "             placeholder=\"you@company.com\"/>" +
        "      <label for=\"password\">Password</label>" +
        "      <input id=\"password\" name=\"password\" type=\"password\"" +
        "             autocomplete=\"current-password\" required" +
        "             placeholder=\"\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\"/>" +
        "      <button type=\"submit\">Sign in</button>" +
        "    </form>" +
        "  </div></body></html>";

    return template.Replace("__CSS__", css).Replace("__ERROR__", errorHtml);
}

// ── Token response DTO ────────────────────────────────────────────────────────
file sealed record TokenResponse(
    [property: System.Text.Json.Serialization.JsonPropertyName("access_token")]
    string? AccessToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("id_token")]
    string? IdToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("token_type")]
    string? TokenType,
    [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")]
    int ExpiresIn);