using IESEnterprise.OpsPortal.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Radzen;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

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

// ── Cookie authentication ─────────────────────────────────────────────────────
//
// Auth flow (Rule 5.21 pattern — mirrors IESEnterprise.Web, no OpenIddict.Client):
//   1. GET  /account/login  → plain HTML form
//   2. POST /account/login  → resource-owner password grant to API /connect/token
//   3. Decode id_token JWT  → copy all claims into cookie principal
//   4. Cookie set → redirect to /
//
// OpenIddict.Client.AspNetCore (authorization_code + PKCE) has been removed.
// The API's OpenIddict server only fully supports the password grant for
// first-party clients; authorization_code was rejected with
// "unsupported_grant_type — Only password grant is supported."
//
// IsPersistent = false — session cookie only, gone on browser close.
// OnValidatePrincipal rejects any cookie issued before this server process
// started, preventing a stale cookie (valid dev cert, old/missing claims)
// from silently loading after an API restart.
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

// ── GET /account/login ────────────────────────────────────────────────────────
app.MapGet("/account/login", (HttpContext ctx) =>
{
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
    // Certificate validation is relaxed ONLY in Development (self-signed localhost certificates).
    var tokenHandler = new HttpClientHandler();
    if (app.Environment.IsDevelopment())
        tokenHandler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    using var httpClient = new HttpClient(tokenHandler);
    httpClient.BaseAddress = new Uri(apiBase);

    // P0-03: no hard-coded fallback outside Development.
    var opsClientSecret = config["OpenIddict:Client:ClientSecret"];
    if (string.IsNullOrWhiteSpace(opsClientSecret))
    {
        if (!app.Environment.IsDevelopment())
        {
            logger.LogError("OpenIddict:Client:ClientSecret is not configured; operator login is disabled.");
            return Results.Redirect("/account/login?error=" +
                Uri.EscapeDataString("Operator login is not configured."));
        }
        opsClientSecret = "OpsPortalSecret-Change-In-Production"; // Development default (see appsettings.Development.json)
    }

    var tokenRequest = new FormUrlEncodedContent(new Dictionary<string, string>
    {
        ["grant_type"] = "password",
        ["username"] = email,
        ["password"] = password,
        ["scope"] = "openid profile email roles offline_access",
        ["client_id"] = config["OpenIddict:Client:ClientId"] ?? "ies-opsportal",
        ["client_secret"] = opsClientSecret,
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
    // Same reasoning as Web: access_token is opaque, id_token carries the
    // readable claims because CompleteAuthorizationAsync on the API adds
    // IdentityToken destination to every custom claim.
    if (string.IsNullOrEmpty(tokenJson.IdToken))
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Authentication failed — id_token missing from response."));

    var jwt = new JwtSecurityToken(tokenJson.IdToken);

    logger.LogInformation("OpsPortal id_token claims: {Claims}",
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
    var allowedBus = JwtVal("allowed_bus");
    var sub = JwtVal("sub");
    var name = JwtVal("name");
    var userEmail = JwtVal("email");

    if (string.IsNullOrEmpty(tenantId))
    {
        logger.LogError(
            "OpsPortal LoginHandler: tenant_id absent from id_token. All claims: {Claims}",
            string.Join(" | ", jwt.Claims.Select(c => $"{c.Type}={c.Value}")));

        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Login error: tenant_id missing from token. Check API logs."));
    }

    // ── Build cookie principal ────────────────────────────────────────────────
    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, sub),
        new("sub",             sub),
        new(ClaimTypes.Name,   name),
        new("name",            name),
        new(ClaimTypes.Email,  userEmail),
        new("email",           userEmail),
        new("tenant_id",       tenantId),
        new("tenant_slug",     tenantSlug),
        new("bu_id",           buId),
        new("allowed_bus",     allowedBus),
        new("urn:oidc:access_token", tokenJson.AccessToken),
    };

    foreach (var rc in jwt.Claims.Where(c =>
        c.Type is "role" or "roles" or ClaimTypes.Role))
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

app.MapRazorComponents<IESEnterprise.OpsPortal.Components.Shared.App>()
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
        "  <title>IES Enterprise \u2014 Ops Portal Sign In</title>" +
        "  <style>__CSS__</style></head><body>" +
        "  <div class=\"card\">" +
        "    <div class=\"logo\">IES Enterprise \u2014 Ops</div>" +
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