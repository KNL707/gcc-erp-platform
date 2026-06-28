using FluentValidation;
using IESEnterprise.Api.Endpoints;
using IESEnterprise.Api.Seed;
using IESEnterprise.CampaignManagement.Infrastructure.DependencyInjection;
using IESEnterprise.CustomerRelationship.Infrastructure.DependencyInjection;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.SalesManagement.Infrastructure.Messaging;
using IESEnterprise.EnterpriseStructure.Infrastructure.Extensions;
using IESEnterprise.FinancialLedger.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Application.Commands.CreateTenant;
using IESEnterprise.Platform.Provisioning.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using IESEnterprise.SalesManagement.Infrastructure.DependencyInjection;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Application.Queries;
using IESEnterprise.SecurityAndAccess.Infrastructure.DependencyInjection;
using IESEnterprise.SecurityAndAccess.Infrastructure.Services;
using MassTransit;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddMultitenancy();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

// ── MediatR ───────────────────────────────────────────────────────────────────
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssemblies(
        typeof(CreateTenantCommand).Assembly,
        typeof(IESEnterprise.EnterpriseStructure.Application.Commands.CreateEnterpriseCommand).Assembly,
        typeof(CreateUserCommand).Assembly,
        typeof(IESEnterprise.FinancialLedger.Application.Commands.InitialiseLedgerCommand).Assembly,
        typeof(IESEnterprise.CustomerRelationship.Application.Commands.CreateAccountCommand).Assembly,
        typeof(CampaignResponseRecordedConsumer).Assembly,
        typeof(IESEnterprise.SalesManagement.Application.Commands.CreateSalesMethodCommand).Assembly,
        typeof(IESEnterprise.CampaignManagement.Application.Commands.CreateCampaignSegmentCommand).Assembly
    );
});

// ── FluentValidation ──────────────────────────────────────────────────────────
builder.Services.AddValidatorsFromAssemblyContaining<CreateTenantCommand>();
builder.Services.AddValidatorsFromAssemblyContaining<IESEnterprise.EnterpriseStructure.Application.Commands.CreateEnterpriseCommand>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateUserCommand>();
builder.Services.AddValidatorsFromAssemblyContaining<IESEnterprise.FinancialLedger.Application.Commands.InitialiseLedgerCommand>();
builder.Services.AddValidatorsFromAssemblyContaining<IESEnterprise.CustomerRelationship.Application.Commands.CreateAccountCommand>();
builder.Services.AddValidatorsFromAssemblyContaining<IESEnterprise.SalesManagement.Application.Commands.CreateSalesMethodCommand>();
builder.Services.AddValidatorsFromAssemblyContaining<IESEnterprise.CampaignManagement.Application.Commands.CreateCampaignSegmentCommand>();

// ── Bounded contexts ──────────────────────────────────────────────────────────
builder.Services.AddEnterpriseStructure(builder.Configuration);
builder.Services.AddSecurityAndAccess(builder.Configuration);
builder.Services.AddFinancialLedger(builder.Configuration);
builder.Services.AddSalesManagement(builder.Configuration);
builder.Services.AddCustomerRelationship(builder.Configuration);
builder.Services.AddCampaignManagement(builder.Configuration);

// ── MassTransit ───────────────────────────────────────────────────────────────
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<CampaignResponseRecordedConsumer>();
    x.AddConsumer<LeadConvertedConsumer>();        
    x.AddConsumer<OpportunityWonConsumer>();       
    x.AddCampaignManagementConsumers();

    x.AddEntityFrameworkOutbox<PlatformDbContext>(o =>
    {
        o.UseSqlServer();
        o.UseBusOutbox();
    });

    x.UsingRabbitMq((ctx, cfg) =>
    {
        var connectionString = builder.Configuration.GetConnectionString("rabbitmq");
        if (!string.IsNullOrEmpty(connectionString))
            cfg.Host(new Uri(connectionString));
        else
            cfg.Host("localhost", "/", h => { h.Username("guest"); h.Password("guest"); });
        cfg.ConfigureEndpoints(ctx);
    });
});

builder.Services.AddProvisioning(builder.Configuration);
builder.Services.AddMemoryCache();

// ── OpenIddict ────────────────────────────────────────────────────────────────
var issuerUrl = builder.Configuration["OpenIddict:Issuer"] ?? "https://localhost:7262";

builder.Services.AddOpenIddict()
    .AddCore(o => o.UseEntityFrameworkCore().UseDbContext<PlatformDbContext>())
    .AddServer(options =>
    {
        options.SetIssuer(new Uri(issuerUrl));
        options.SetAuthorizationEndpointUris("/connect/authorize")
               .SetTokenEndpointUris("/connect/token")
               .SetEndSessionEndpointUris("/connect/logout")
               .SetIntrospectionEndpointUris("/connect/introspect");
        options.AllowPasswordFlow();
        options.AllowAuthorizationCodeFlow().AllowRefreshTokenFlow().AllowClientCredentialsFlow();
        options.SetAccessTokenLifetime(TimeSpan.FromHours(8))
               .SetRefreshTokenLifetime(TimeSpan.FromDays(14))
               .SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(5));
        options.AddDevelopmentEncryptionCertificate().AddDevelopmentSigningCertificate();
        options.UseAspNetCore()
               .EnableAuthorizationEndpointPassthrough()
               .EnableTokenEndpointPassthrough()
               .EnableEndSessionEndpointPassthrough()
               .EnableStatusCodePagesIntegration();
        options.RegisterScopes(
            OpenIddictConstants.Scopes.OpenId, OpenIddictConstants.Scopes.Profile,
            OpenIddictConstants.Scopes.Email, OpenIddictConstants.Scopes.Roles,
            OpenIddictConstants.Scopes.OfflineAccess);
    })
    .AddValidation(o => { o.UseLocalServer(); o.UseAspNetCore(); });

builder.Services.AddRazorPages();

// ── Cookie authentication ─────────────────────────────────────────────────────
// SlidingExpiration=false: cookie does not silently extend on each request.
//
// OnValidatePrincipal: rejects any cookie issued before the current server
// startup time. This forces a fresh login after every API restart during
// development, preventing the stale-cookie / "Unknown" display name problem
// that occurs when the dev signing cert accepts old cookies across restarts.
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
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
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
        if (ctx.Request.Path.StartsWithSegments("/connect") ||
            ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };

    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

builder.Services.AddAuthorization(options =>
{
    options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder(
            CookieAuthenticationDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser().Build();
    options.FallbackPolicy = null;
});

builder.Services.AddOpenApi();
builder.Services.AddHostedService<OpenIddictSeeder>();
builder.Services.AddHostedService<IESEnterprise.Platform.Provisioning.Infrastructure.DevTenantSeeder>();

// ── Build ─────────────────────────────────────────────────────────────────────
var app = builder.Build();

var seederLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("AdminUserSeeder");
await AdminUserSeeder.SeedAsync(app.Services, seederLogger);

app.MapDefaultEndpoints();
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapRazorPages();
app.MapOpenIddictEndpoints();
app.UseHttpsRedirection();
app.UseAuthentication();

app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/connect")
        && !ctx.Request.Path.StartsWithSegments("/.well-known")
        && !ctx.Request.Path.StartsWithSegments("/account"),
    branch => branch.UseTenantResolution());

app.UseAuthorization();

app.MapEnterpriseEndpoints();
app.MapProvisioningEndpoints();
app.MapCampaignEndpoints();
app.MapCrmEndpoints();
app.MapSalesEndpoints();
app.MapSecurityEndpoints();

// ── GET /connect/authorize ────────────────────────────────────────────────────
app.MapGet("/connect/authorize", async (HttpContext ctx) =>
{
    var result = await ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    if (result.Succeeded)
        return await CompleteAuthorizationAsync(ctx);

    var returnUrl = "/connect/authorize" + ctx.Request.QueryString.ToString();
    return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
});

// ── GET /account/login ────────────────────────────────────────────────────────
app.MapGet("/account/login", (HttpContext ctx) =>
{
    var returnUrl = ctx.Request.Query["returnUrl"].ToString();
    var error = ctx.Request.Query["error"].ToString();
    var errorHtml = string.IsNullOrEmpty(error)
        ? string.Empty
        : $"<p class=\"error\">{System.Net.WebUtility.HtmlEncode(error)}</p>";
    return Results.Content(BuildLoginHtml(errorHtml, returnUrl), "text/html");
});

// ── POST /account/login ───────────────────────────────────────────────────────
// PERMANENT: all DB lookups delegated to GetLoginContextQuery via IMediator.
// Program.cs never touches domain repositories — Port-First rule enforced.
app.MapPost("/account/login", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var password = form["password"].ToString();
    var returnUrl = form["returnUrl"].ToString();

    if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/connect/authorize"))
        returnUrl = "/";

    // Resolve tenant context manually — this path is excluded from middleware
    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var demoTenant = await tenantStore.FindBySlugAsync("demo", ctx.RequestAborted);
    var tenantId = demoTenant?.TenantId.Value ?? Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e");
    var tenantSlug = demoTenant?.Slug ?? "demo";
    var tenantIdVo = new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId);

    var tenantContext = ctx.RequestServices.GetRequiredService<TenantContext>();
    tenantContext.Resolve(tenantIdVo, tenantSlug);

    // Hash password — must match AdminUserSeeder.HashPassword (SHA256)
    var passwordHash = Convert.ToBase64String(
        System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(password)));

    // Delegate all domain lookups to the Application layer
    var mediator = ctx.RequestServices.GetRequiredService<IMediator>();
    var loginCtx = await mediator.Send(
        new GetLoginContextQuery(email, passwordHash, tenantId),
        ctx.RequestAborted);

    if (loginCtx is null)
    {
        return Results.Redirect(
            "/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl) +
            "&error=" + Uri.EscapeDataString("Invalid email or password."));
    }

    // Build cookie principal with full claim set.
    // bu_id: emit empty string when user has no DataAccessPolicy assigned yet
    // so BlazorCurrentUserContext does not misread Guid.Empty as a real BU ID.
    var buIdClaim = loginCtx.PrimaryBusinessUnitId != Guid.Empty
        ? loginCtx.PrimaryBusinessUnitId.ToString()
        : string.Empty;

    var claims = new List<Claim>
    {
        new(OpenIddictConstants.Claims.Subject, loginCtx.UserId.ToString()),
        new(OpenIddictConstants.Claims.Email,   loginCtx.Email),
        new(OpenIddictConstants.Claims.Name,    loginCtx.FullName),
        new("tenant_id",   tenantId.ToString()),
        new("tenant_slug", tenantSlug),
        new("bu_id",       buIdClaim),
        new("allowed_bus", loginCtx.AllowedBusinessUnits),
    };

    foreach (var roleName in loginCtx.RoleNames)
        claims.Add(new Claim(ClaimTypes.Role, roleName));

    var identity = new ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddictConstants.Claims.Name,
        ClaimTypes.Role);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        new AuthenticationProperties { IsPersistent = false });

    return Results.Redirect(returnUrl);
})
.DisableAntiforgery();

// ── Logout ────────────────────────────────────────────────────────────────────
app.MapGet("/connect/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.SignOut(authenticationSchemes:
    [
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
    ]);
});

app.MapPost("/connect/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.SignOut(authenticationSchemes:
    [
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
    ]);
});

app.Run();

// ── CompleteAuthorizationAsync ────────────────────────────────────────────────
static async Task<IResult> CompleteAuthorizationAsync(HttpContext ctx)
{
    var cookieResult = await ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    if (!cookieResult.Succeeded)
    {
        var ru = "/connect/authorize" + ctx.Request.QueryString.ToString();
        return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(ru));
    }

    var cp = cookieResult.Principal!;

    var identity = new ClaimsIdentity(
        authenticationType: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
        nameType: OpenIddictConstants.Claims.Name,
        roleType: ClaimTypes.Role);

    static Claim Dest(string type, string value, params string[] dests)
    {
        var c = new Claim(type, value);
        c.SetDestinations(dests);
        return c;
    }

    string Val(string t) => cp.FindFirstValue(t) ?? string.Empty;

    identity.AddClaim(Dest(OpenIddictConstants.Claims.Subject,
        Val(OpenIddictConstants.Claims.Subject),
        OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken));

    identity.AddClaim(Dest(OpenIddictConstants.Claims.Email,
        Val(OpenIddictConstants.Claims.Email),
        OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken));

    identity.AddClaim(Dest(OpenIddictConstants.Claims.Name,
        Val(OpenIddictConstants.Claims.Name),
        OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken));

    // FIX: Add IdentityToken destination to all custom claims.
    // Web\Program.cs reads claims from id_token (not access_token) because
    // the access token is opaque to the client. Any claim with AccessToken-only
    // destination is invisible to the Web login handler → "Unknown" display name,
    // missing tenant_id, missing bu_id, missing roles in the cookie principal.
    identity.AddClaim(Dest("tenant_id", Val("tenant_id"),
        OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken));

    identity.AddClaim(Dest("tenant_slug", Val("tenant_slug"),
        OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken));

    identity.AddClaim(Dest("bu_id", Val("bu_id"),
        OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken));

    identity.AddClaim(Dest("allowed_bus", Val("allowed_bus"),
        OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken));

    foreach (var rc in cp.FindAll(ClaimTypes.Role))
        identity.AddClaim(Dest(ClaimTypes.Role, rc.Value,
            OpenIddictConstants.Destinations.AccessToken,
            OpenIddictConstants.Destinations.IdentityToken));

    var rawTenantId = Val("tenant_id");
    if (string.IsNullOrWhiteSpace(rawTenantId) || rawTenantId == Guid.Empty.ToString())
    {
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsync("tenant_id claim missing from cookie principal.");
        return Results.Empty;
    }

    var principal = new ClaimsPrincipal(identity);
    principal.SetScopes(
        OpenIddictConstants.Scopes.OpenId, OpenIddictConstants.Scopes.Profile,
        OpenIddictConstants.Scopes.Email, OpenIddictConstants.Scopes.Roles);
    principal.SetResources("IESEnterprise");

    return Results.SignIn(principal,
        authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
}

// ── BuildLoginHtml ────────────────────────────────────────────────────────────
static string BuildLoginHtml(string errorHtml, string returnUrl)
{
    const string css =
        "*, *::before, *::after{box-sizing:border-box;margin:0;padding:0}" +
        "body{font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;" +
        "background:#0f1117;color:#e2e8f0;display:flex;align-items:center;" +
        "justify-content:center;min-height:100vh}" +
        ".card{background:#1a1d27;border:1px solid #2d3148;border-radius:12px;" +
        "padding:40px 36px;width:100%;max-width:400px}" +
        ".logo{font-size:22px;font-weight:700;color:#6366f1;margin-bottom:8px}" +
        ".subtitle{font-size:13px;color:#64748b;margin-bottom:28px}" +
        "label{display:block;font-size:13px;color:#94a3b8;margin-bottom:6px}" +
        "input[type=email],input[type=password]{display:block;width:100%;" +
        "background:#0f1117;border:1px solid #2d3148;border-radius:8px;" +
        "padding:10px 14px;font-size:14px;color:#e2e8f0;margin-bottom:18px;" +
        "outline:none;transition:border-color .15s}" +
        "input:focus{border-color:#6366f1}" +
        "button{width:100%;background:#6366f1;color:#fff;border:none;" +
        "border-radius:8px;padding:11px;font-size:14px;font-weight:600;" +
        "cursor:pointer;transition:background .15s}" +
        "button:hover{background:#4f52c9}" +
        ".error{background:#3b1f1f;border:1px solid #7f1d1d;border-radius:8px;" +
        "color:#fca5a5;font-size:13px;padding:10px 14px;margin-bottom:18px}";

    return "<!DOCTYPE html><html lang=\"en\"><head>" +
           "<meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>" +
           "<title>IES Enterprise \u2014 Sign In</title>" +
           $"<style>{css}</style></head><body><div class=\"card\">" +
           "<div class=\"logo\">IES Enterprise</div>" +
           "<div class=\"subtitle\">Sign in to continue</div>" +
           errorHtml +
           "<form method=\"post\" action=\"/account/login\">" +
           $"<input type=\"hidden\" name=\"returnUrl\" value=\"{System.Net.WebUtility.HtmlEncode(returnUrl)}\"/>" +
           "<label for=\"email\">Email address</label>" +
           "<input id=\"email\" name=\"email\" type=\"email\" autocomplete=\"email\" required autofocus placeholder=\"you@company.com\"/>" +
           "<label for=\"password\">Password</label>" +
           "<input id=\"password\" name=\"password\" type=\"password\" autocomplete=\"current-password\" required placeholder=\"\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\"/>" +
           "<button type=\"submit\">Sign in</button>" +
           "</form></div></body></html>";
}

// ── OpenIddict application seeder ─────────────────────────────────────────────
public sealed class OpenIddictSeeder(IServiceProvider serviceProvider) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        if (await manager.FindByClientIdAsync("ies-web", cancellationToken) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = "ies-web",
                ClientSecret = "WebAppSecret-Change-In-Production",
                DisplayName = "IES Enterprise Web",
                ClientType = OpenIddictConstants.ClientTypes.Confidential,
                ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
                RedirectUris =
                {
                    new Uri("https://localhost:7111/signin-oidc"),
                    new Uri("http://localhost:5089/signin-oidc"),
                },
                PostLogoutRedirectUris =
                {
                    new Uri("https://localhost:7111/signout-callback-oidc"),
                    new Uri("http://localhost:5089/signout-callback-oidc"),
                },
                Permissions =
                {
                    OpenIddictConstants.Permissions.Endpoints.Authorization,
                    OpenIddictConstants.Permissions.Endpoints.Token,
                    OpenIddictConstants.Permissions.Endpoints.EndSession,
                    OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                    OpenIddictConstants.Permissions.GrantTypes.RefreshToken,
                    OpenIddictConstants.Permissions.ResponseTypes.Code,
                    OpenIddictConstants.Permissions.Scopes.Email,
                    OpenIddictConstants.Permissions.Scopes.Profile,
                    OpenIddictConstants.Permissions.Scopes.Roles,
                    $"{OpenIddictConstants.Permissions.Prefixes.Scope}offline_access",
                },
            }, cancellationToken);
        }

        if (await manager.FindByClientIdAsync("ies-opsportal", cancellationToken) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = "ies-opsportal",
                ClientSecret = "OpsPortalSecret-Change-In-Production",
                DisplayName = "IES Enterprise Ops Portal",
                ClientType = OpenIddictConstants.ClientTypes.Confidential,
                ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
                RedirectUris =
                {
                    new Uri("https://localhost:7016/signin-oidc"),
                    new Uri("http://localhost:5298/signin-oidc"),
                },
                PostLogoutRedirectUris =
                {
                    new Uri("https://localhost:7016/signout-callback-oidc"),
                    new Uri("http://localhost:5298/signout-callback-oidc"),
                },
                Permissions =
                {
                    OpenIddictConstants.Permissions.Endpoints.Authorization,
                    OpenIddictConstants.Permissions.Endpoints.Token,
                    OpenIddictConstants.Permissions.Endpoints.EndSession,
                    OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                    OpenIddictConstants.Permissions.GrantTypes.RefreshToken,
                    OpenIddictConstants.Permissions.ResponseTypes.Code,
                    OpenIddictConstants.Permissions.Scopes.Email,
                    OpenIddictConstants.Permissions.Scopes.Profile,
                    OpenIddictConstants.Permissions.Scopes.Roles,
                    $"{OpenIddictConstants.Permissions.Prefixes.Scope}offline_access",
                },
            }, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}