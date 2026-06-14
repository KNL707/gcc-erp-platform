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


// ── Circuit-scoped auth accessors ─────────────────────────────────────────────
// TenantSlugAccessor  — populated by TenantAwareComponentBase, read by ApiClient
//                       to attach X-Tenant-Slug header on every outbound request.
// BearerTokenAccessor — populated by TenantAwareComponentBase from the "access_token"
//                       cookie claim; read by ApiClient to attach Authorization: Bearer.
builder.Services.AddScoped<TenantSlugAccessor>();
builder.Services.AddScoped<BearerTokenAccessor>();
builder.Services.AddScoped<ICurrentUserContext>(sp =>
    new BlazorCurrentUserContext(
        sp.GetRequiredService<AuthenticationStateProvider>(),
        sp.GetRequiredService<TenantSlugAccessor>(),
        sp.GetRequiredService<BearerTokenAccessor>()));

// Add this line alongside other scoped service registrations (near ApiClient registration).
// EnterpriseContext is Scoped — one per Blazor circuit (server-side session).
builder.Services.AddScoped<IESEnterprise.Web.Services.EnterpriseContext>();

// ── API HttpClient ────────────────────────────────────────────────────────────
// Aspire injects services__api__https__0 / services__api__http__0 at runtime.
// appsettings.Development.json mirrors these keys as a local fallback (rule 5.17).
// Never hardcode the URL here — ports change on every Aspire restart.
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
    // Dev only — accept self-signed Aspire dev certificate.
    // Remove in production and configure a trusted certificate instead.
    ServerCertificateCustomValidationCallback =
        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
    // Never follow 302 redirects — a redirect means the API returned a login
    // page instead of JSON, which should surface as an error to the caller.
    AllowAutoRedirect = false
})
.AddStandardResilienceHandler();

builder.Services.AddScoped<ApiClient>();

// ── Authentication — Cookie + password grant to API ───────────────────────────
// Auth flow (no OIDC code flow, no OpenIddict client on the Web side):
//   1. User GETs /account/login → served a plain HTML form (no Blazor).
//   2. Form POSTs to /account/login (this server).
//   3. Handler POSTs resource-owner password grant to API /connect/token.
//   4. API validates credentials, returns signed JWT access token.
//   5. Handler decodes JWT, copies all claims + raw token into a cookie identity.
//   6. Cookie is set; user is redirected to /.
//   7. All Blazor components inherit TenantAwareComponentBase which reads
//      "tenant_id", "tenant_slug", "bu_id" from the cookie principal and
//      populates TenantSlugAccessor + BearerTokenAccessor for ApiClient.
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
        // Blazor SignalR circuit requests must never receive a 302 redirect —
        // the browser cannot follow a redirect on a WebSocket or fetch request.
        // Return 401 so TenantAwareComponentBase can show the ClaimError banner
        // rather than the browser navigating away mid-circuit.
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
app.UseAuthentication();    // must precede UseAuthorization and UseAntiforgery
app.UseAuthorization();
app.UseAntiforgery();

app.MapDefaultEndpoints();
app.MapRazorPages();

// ── GET /account/login ────────────────────────────────────────────────────────
app.MapGet("/account/login", (HttpContext ctx) =>
{
    // Already authenticated — skip the login form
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

    // ── Resolve API base URL (same logic as HttpClient factory above) ─────────
    var config = ctx.RequestServices.GetRequiredService<IConfiguration>();
    var logger = ctx.RequestServices.GetRequiredService<ILoggerFactory>()
                                     .CreateLogger("LoginHandler");
    var apiBase =
        config["services__api__https__0"]
        ?? config["services__api__http__0"]
        ?? "https://localhost:7262";

    // ── POST resource-owner password grant to API /connect/token ─────────────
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
        logger.LogError(ex, "LoginHandler: could not reach API token endpoint at {Base}", apiBase);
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

    // ── Decode JWT payload ────────────────────────────────────────────────────
    // JwtSecurityToken reads the raw payload without signature validation —
    // validation is the API's responsibility. We only need the claim values here.
    // OpenIddict access token is opaque - JwtSecurityToken cannot extract claims from it.
    // The id_token is always a plain signed JWT with all IdentityToken-destination claims.
    if (string.IsNullOrEmpty(tokenJson.IdToken))
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Authentication failed - id_token missing from response."));

    var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(tokenJson.IdToken);

    // Log all claims on first login — confirms tenant_id is present after
    // the OpenIddictEndpoints.cs AC() helper fix.
    logger.LogInformation("JWT claims from API: {Claims}",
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
    var sub = JwtVal("sub");
    var name = JwtVal("name");
    var userEmail = JwtVal("email");

    // ── Hard-fail if tenant_id is missing ─────────────────────────────────────
    // This means OpenIddictEndpoints.cs did not include tenant_id in the token.
    // Fix: ensure AC() helper is used in OpenIddictEndpoints.cs (see that file).
    if (string.IsNullOrEmpty(tenantId))
    {
        logger.LogError(
            "LoginHandler: tenant_id is absent from the JWT. " +
            "Verify OpenIddictEndpoints.cs uses the AC() helper to set claim destinations " +
            "BEFORE calling identity.AddClaim(). All claims: {Claims}",
            string.Join(" | ", jwt.Claims.Select(c => $"{c.Type}={c.Value}")));

        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString(
                "Login configuration error: tenant_id missing from token. Check API logs."));
    }

    // ── Build cookie identity ─────────────────────────────────────────────────
    // All claims copied from JWT into the cookie so TenantAwareComponentBase
    // can read them synchronously from the AuthenticationState principal
    // without making any additional HTTP calls.
    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, sub),
        new("sub",             sub),
        new(ClaimTypes.Name,   name),
        new(ClaimTypes.Email,  userEmail),
        new("tenant_id",       tenantId),
        new("tenant_slug",     tenantSlug),
        new("bu_id",           buId),
        // Raw access token stored under "access_token".
        // TenantAwareComponentBase reads it via BearerTokenAccessor so
        // ApiClient can attach it as Authorization: Bearer on every request.
        new("urn:oidc:access_token",    tokenJson.AccessToken),
    };

    // Copy role claims — JWT may use "role" (OpenIddict) or ClaimTypes.Role
    foreach (var rc in jwt.Claims.Where(c => c.Type is "role" or "roles" or ClaimTypes.Role))
        claims.Add(new Claim(ClaimTypes.Role, rc.Value));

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

// ── Blazor Server ─────────────────────────────────────────────────────────────
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

// ── BuildLoginHtml ────────────────────────────────────────────────────────────
// Plain HTML login form — rendered before Blazor is initialised so there is
// no dependency on the Blazor circuit or authentication state.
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