using FluentValidation;
using IESEnterprise.Api.Auth;
using IESEnterprise.Api.Endpoints;
using IESEnterprise.Api.Messaging;
using IESEnterprise.Api.Seed;
using IESEnterprise.AuditLog.Infrastructure.DependencyInjection;
using IESEnterprise.AuditLog.Infrastructure.Messaging;
using IESEnterprise.CampaignManagement.Infrastructure.DependencyInjection;
using IESEnterprise.CampaignManagement.Infrastructure.Messaging;
using IESEnterprise.CustomerRelationship.Infrastructure.DependencyInjection;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.EnterpriseStructure.Infrastructure.Extensions;
using IESEnterprise.FinancialLedger.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Application.Commands;
using IESEnterprise.Platform.Provisioning.Application.Queries;
using IESEnterprise.Platform.Provisioning.Infrastructure;
using IESEnterprise.Platform.Provisioning.Infrastructure.Archival;
using IESEnterprise.Platform.Provisioning.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Outbox;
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
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;
using System.Threading.RateLimiting;



var builder = WebApplication.CreateBuilder(args);
Console.WriteLine("### BUILD MARKER — if you see this, you're running the new code ###");
builder.AddServiceDefaults();
builder.Services.AddMultitenancy();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddScoped<IOutboxDispatcher, MassTransitOutboxDispatcher>();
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
    x.AddConsumer<TenantSubmittedForApprovalConsumer>();
    x.AddConsumer<TenantSuspendedConsumer>();
    x.AddConsumer<ArchiveTenantAfterGracePeriodConsumer>();
    x.AddConsumer<TenantApprovedConsumer>();
    x.AddSalesManagementConsumers();
    x.AddCampaignManagementConsumers();
    x.AddDelayedMessageScheduler();
    x.AddConsumer<TenantLifecycleAuditConsumer>();

    // NOTE — Session L6: a UserCreatedDirectoryConsumer registration was added
    // and then removed here. It was based on a misread of TenantAdminSeeder.cs's
    // own comment ("CreateUserHandler -> domain event -> outbox ->
    // UserCreatedDirectoryConsumer"), which turned out to describe an INTENDED
    // pipeline, not one that was actually built — the class doesn't exist
    // anywhere in the codebase (confirmed via solution-wide search).
    //
    // A follow-up attempt to fix the underlying "only the seeded admin works"
    // bug by swapping /account/login/identify to ResolveTenantIdByEmailQuery
    // (bypassing the directory table entirely) was ALSO reverted — see that
    // handler's own comment below — because it caused a live 500 crash
    // (SecurityDbContext cannot be constructed before a tenant is resolved,
    // and resolving the tenant is the whole point of that step). The
    // directory-based lookup is very likely the only architecturally valid
    // pre-auth cross-tenant mechanism in this system. The real fix is
    // building the missing consumer for real, so the directory gets
    // populated for every user, not just seeded admins — not routing around
    // the directory. Not attempted here — needs the actual CreateUserHandler
    // and its domain-event shape confirmed first, not guessed.
    //
    // If a real UserCreatedDirectoryConsumer is ever added, register it here
    // — but confirm the class actually exists first.
    x.AddConsumer<UserCreatedDirectoryConsumer>();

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
            cfg.Host("localhost", "/", h => { h.Username("admin"); h.Password("Rbmq@1234"); });

        cfg.UseConsumeFilter(typeof(TenantContextConsumeFilter<>), ctx);
        // Session 7 — real 30-day delayed redelivery, not polling. Requires the
        // rabbitmq_delayed_message_exchange plugin (confirmed enabled: [E*] in
        // `rabbitmq-plugins list` against the running container).

        cfg.UseDelayedMessageScheduler();

        cfg.ConfigureEndpoints(ctx);
    });
});

builder.Services.AddScoped<IArchiveExportService, NullArchiveExportService>();
builder.Services.AddProvisioning(builder.Configuration);
builder.Services.AddMemoryCache();
builder.Services.AddAuditLog(builder.Configuration);

// ── OpenIddict ────────────────────────────────────────────────────────────────
// NOTE (Session 5): this Server/Validation registration is unchanged — it's how
// the Api issues tokens to Web/OpsPortal. A separate AddClient() registration
// for the Api's role as a client OF each tenant's external IdP is deliberately
// NOT added yet — see the "pending confirmation" note at the SSO branch below.
var issuerUrl = builder.Configuration["OpenIddict:Issuer"] ?? "https://localhost:7262";

builder.Services.AddOpenIddict()
    .AddCore(o => o.UseEntityFrameworkCore().UseDbContext<PlatformDbContext>())
    .AddClient(options =>
    {
        // This is the Api acting as a CLIENT of each tenant's external IdP —
        // distinct from the AddServer() block below, where the Api is itself
        // the server issuing tokens to Web/OpsPortal.
        options.AllowAuthorizationCodeFlow();

        // REQUIRED — OpenIddictClientConfiguration.PostConfigure validates this
        // eagerly at startup and refuses to start without it once
        // AllowAuthorizationCodeFlow() is set. This was missing; it's why the
        // host crashed on "The redirection endpoint must be enabled..." the
        // moment AuthenticationSchemeProvider got constructed. The route
        // itself already exists — see /callback/login/external mapped below
        // (~line 508+7 after this insertion) — this just tells OpenIddict.Client
        // that route is the redirection endpoint. Static because the redirect
        // path itself doesn't vary per tenant, only the per-tenant Issuer/
        // ClientId/ClientSecret built dynamically by TenantAwareClientService
        // (Approach A) do.
        options.SetRedirectionEndpointUris("/callback/login/external");

        // TODO before production: replace with real, persisted certificates.
        // Dev certs are ephemeral per-process — fine for local/dev only.
        options.AddDevelopmentEncryptionCertificate()
               .AddDevelopmentSigningCertificate();

        options.UseAspNetCore()
               .EnableRedirectionEndpointPassthrough();

        options.UseSystemNetHttp();

        // No static AddRegistration() calls here — every registration is
        // built per-request by TenantAwareClientService (Approach A).
    })
    .AddServer(options =>
    {
        options.SetIssuer(new Uri(issuerUrl.TrimEnd('/') + "/"));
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

// Approach A — swap the default OpenIddictClientService for the derived one
// that builds registrations dynamically per tenant. Must come AFTER AddClient()
// registers the default, and must stay Singleton to match OpenIddict's own
// registration lifetime for this service.
builder.Services.Replace(
    ServiceDescriptor.Singleton<OpenIddict.Client.OpenIddictClientService,
        IESEnterprise.Api.Auth.TenantAwareClientService>());

builder.Services.AddRazorPages();

// ── Cookie authentication ─────────────────────────────────────────────────────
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
builder.Services.AddHostedService<DevTenantSeeder>();
builder.Services.AddHostedService<PlatformOperatorSeeder>();
builder.Services.AddHostedService<CampaignOutboxPublisher>();
builder.Services.AddHostedService<CrmOutboxPublisher>();

// ── Session 6 — ApiRateLimitPerMinute: hard-block, no bypass ──────────────────
// TenantQuotaContext is populated once per request (see the small middleware
// right before UseRateLimiter() below) so the partition factory below — which
// must be synchronous — never needs to block on a DB call itself.
builder.Services.AddMemoryCache();
builder.Services.AddScoped<TenantQuotaContext>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            "{\"error\":\"rate_limit_exceeded\",\"message\":\"Too many requests for this tenant. Please slow down.\"}",
            ct);
    };

    options.AddPolicy("WorkspaceLookup", httpContext =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 4,
                QueueLimit = 0 // reject immediately — anti-enumeration, not fairness/backpressure
            }));

    // A single global limiter, partitioned per tenant. No named policy is
    // attached per-endpoint — every tenant-scoped request goes through this,
    // matching Decision #4's "no bypass" requirement.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var tenantContext = httpContext.RequestServices.GetService<ITenantContext>();

        // Unresolved tenant (platform/account/connect paths — already excluded
        // from tenant resolution) never gets tenant-scoped rate limiting here.
        if (tenantContext is not { IsResolved: true })
            return RateLimitPartition.GetNoLimiter("no-tenant");

        var partitionKey = $"tenant:{tenantContext.CurrentTenantSlug}";
        var quotaCtx = httpContext.RequestServices.GetRequiredService<TenantQuotaContext>();
        var limit = quotaCtx.ApiRateLimitPerMinute;

        // Quotas.ApiRateLimitPerMinute is nullable — null means unlimited
        // (see TenantQuotas VO doc comment: "null = unlimited").
        if (limit is null)
            return RateLimitPartition.GetNoLimiter(partitionKey);

        return RateLimitPartition.GetSlidingWindowLimiter(partitionKey, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = limit.Value,
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 4,
            QueueLimit = 0,           // no queueing — reject immediately, genuine 429
            AutoReplenishment = true,
        });
    });
});

// ── Build ─────────────────────────────────────────────────────────────────────
var app = builder.Build();
app.UseStaticFiles();

var forwardedHeaderOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
// ngrok's forwarding source isn't a fixed known proxy IP, so trust is opened
// up for local tunnel testing. TIGHTEN THIS for real production — restrict
// KnownProxies/KnownNetworks to your actual load balancer/reverse proxy.
forwardedHeaderOptions.KnownNetworks.Clear();
forwardedHeaderOptions.KnownProxies.Clear();

app.UseForwardedHeaders(forwardedHeaderOptions);

app.UseHttpsRedirection(); // must come AFTER UseForwardedHeaders

var seederLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("AdminUserSeeder");
await AdminUserSeeder.SeedAsync(app.Services, seederLogger);

//app.UseMiddleware<IESEnterprise.Platform.Multitenancy.TenantResolutionMiddleware>();

app.MapDefaultEndpoints();
if (app.Environment.IsDevelopment()) app.MapOpenApi();

// Cosmetic only — the Aspire dashboard links to the service root by default.
// This project is a Minimal API + a couple of pre-auth Razor Pages; it has no
// real "home page", so without this, clicking the link in Aspire's Resources
// view always 404s. Not required for any functionality.
app.MapGet("/", () => Results.Ok(new { status = "healthy", service = "IESEnterprise.Api" }))
    .AllowAnonymous()
    .ExcludeFromDescription();

app.MapRazorPages();
app.MapOpenIddictEndpoints();
app.UseHttpsRedirection();
app.UseAuthentication();

app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/connect")
        && !ctx.Request.Path.StartsWithSegments("/.well-known")
        && !ctx.Request.Path.StartsWithSegments("/account"),
    branch => branch.UseTenantResolution());

// Session 6 — loads (and short-lived-caches) the resolved tenant's
// ApiRateLimitPerMinute BEFORE UseRateLimiter() runs, since the rate
// limiter's partition factory below must be synchronous and cannot itself
// await a DB call. IMemoryCache TTL keeps this off the hot path after the
// first request per tenant per minute.
app.Use(async (ctx, next) =>
{
    var tenantContext = ctx.RequestServices.GetService<ITenantContext>();
    if (tenantContext is { IsResolved: true })
    {
        var cache = ctx.RequestServices.GetRequiredService<IMemoryCache>();
        var cacheKey = $"tenant-quota:{tenantContext.CurrentTenantId}";

        var rateLimit = await cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
            var tenantRepo = ctx.RequestServices
                .GetRequiredService<IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories.ITenantRepository>();
            var tenant = await tenantRepo.FindByIdAsync(
                new IESEnterprise.Platform.Provisioning.Domain.ValueObjects.TenantId(
                    tenantContext.CurrentTenantId.Value),
                ctx.RequestAborted);
            return tenant?.Quotas?.ApiRateLimitPerMinute;
        });

        ctx.RequestServices.GetRequiredService<TenantQuotaContext>().ApiRateLimitPerMinute = rateLimit;
    }

    await next(ctx);
});

// Session 6 — ApiRateLimitPerMinute: hard-block, genuine 429, no bypass.
// Must come AFTER UseTenantResolution() — the partition key reads
// ITenantContext.CurrentTenantId, which tenant resolution just populated.
app.UseRateLimiter();

app.UseAuthorization();

app.MapTenantEndpoints();
app.MapTenantAdminSetupEndpoints();
app.MapEnterpriseEndpoints();
app.MapProvisioningEndpoints();
app.MapCampaignEndpoints();
app.MapCrmEndpoints();
app.MapSalesEndpoints();
app.MapProductCatalogEndpoints();
app.MapSecurityEndpoints();
app.MapWorkspaceLookupEndpoints();

// ── GET /connect/authorize ────────────────────────────────────────────────────
app.MapGet("/connect/authorize", async (HttpContext ctx) =>
{
    var result = await ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    if (result.Succeeded)
        return await CompleteAuthorizationAsync(ctx);

    var returnUrl = "/connect/authorize" + ctx.Request.QueryString.ToString();
    return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
});

// ── STEP 1 — GET /account/login : email-only form ────────────────────────────
// Session 5: this used to be a single email+password form. It's now the first
// of two steps because the OIDC-vs-local decision must be made BEFORE we know
// whether to even show a password field — federating to an external IdP means
// the browser leaves this site entirely.
app.MapGet("/account/login", (HttpContext ctx) =>
{
    var returnUrl = ctx.Request.Query["returnUrl"].ToString();
    var error = ctx.Request.Query["error"].ToString();
    var errorHtml = string.IsNullOrEmpty(error)
        ? string.Empty
        : $"<p class=\"error\">{System.Net.WebUtility.HtmlEncode(error)}</p>";
    return Results.Content(BuildEmailStepHtml(errorHtml, returnUrl), "text/html");
});

// ── STEP 2 — POST /account/login/identify : resolve tenant, decide OIDC vs local ──
app.MapPost("/account/login/identify", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var returnUrl = form["returnUrl"].ToString();

    if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/connect/authorize"))
        returnUrl = "/";

    if (string.IsNullOrWhiteSpace(email))
    {
        return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl) +
            "&error=" + Uri.EscapeDataString("Email is required."));
    }

    var mediator = ctx.RequestServices.GetRequiredService<IMediator>();

    // ── SESSION L6 — REVERTED ────────────────────────────────────────────────
    // A prior version of this handler called ResolveTenantIdByEmailQuery
    // (IUserRepository.FindTenantIdByEmailAsync) instead of the directory
    // lookup below, on the theory that it would fix regular (non-admin) users
    // being unable to log in. That caused a WORSE regression: a live 500
    // crash (InvalidOperationException: "Tenant has not been resolved for
    // this request"), confirmed via stack trace, not just a theory.
    //
    // Root cause: SecurityDbContext's DI registration (SecurityExtensions.cs)
    // reads ITenantContext.CurrentTenantSlug to pick which physical database
    // to connect to (Isolated tenants each have their own DB; Standard/Pool
    // tenants share one). At this exact point in the flow, no tenant is
    // resolved yet — that is the whole question this step exists to answer.
    // IUserRepository.FindTenantIdByEmailAsync's own IgnoreQueryFilters()
    // only bypasses EF's row-level tenant filter INSIDE an already-connected
    // database — it does nothing about which physical database to connect
    // to in the first place. The query is structurally circular: it cannot
    // run without a tenant already being known.
    //
    // TenantUserDirectoryEntry (Platform.Provisioning, backed by
    // PlatformDbContext — the one database that does NOT require tenant
    // resolution) is very likely the ONLY architecturally valid way to do a
    // genuine cross-tenant, pre-auth lookup in this system, not an
    // admin-only shortcut. Reverted to it below. The real, still-open
    // problem — regular users aren't in this directory by current design —
    // is a genuine architecture question, not something to route around in
    // this handler. Needs a real decision on how regular users get into the
    // directory (or an alternative resolution mechanism), not another
    // client-code swap.
    var workspaces = await mediator.Send(new FindWorkspacesForEmailQuery(email), ctx.RequestAborted);

    if (workspaces.Count == 0)
    {
        return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl) +
            "&error=" + Uri.EscapeDataString("Invalid email or password."));
    }

    if (workspaces.Count > 1)
    {
        // Stopgap per earlier agreement — treat as failure until a real picker exists.
        return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl) +
            "&error=" + Uri.EscapeDataString("Invalid email or password."));
    }

    // Exactly one match — resolve slug -> the real Tenant record to get TenantId.
    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var tenant = await tenantStore.FindBySlugAsync(workspaces[0].TenantSlug, ctx.RequestAborted);

    if (tenant is null)
    {
        // Directory says this email belongs to a workspace that no longer resolves
        // (deleted/renamed since the directory entry was written) — same generic
        // failure, not a 500.
        return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl) +
            "&error=" + Uri.EscapeDataString("Invalid email or password."));
    }

    var tenantId = tenant.TenantId; // proceed exactly as the old code did from here

    // ─────────────────────────────────────────────────────────────────────

    var sso = await mediator.Send(new GetTenantSsoConfigQuery(tenantId.Value), ctx.RequestAborted);

    if (sso is not null)
    {
        // Approach A — the RegistrationId is the tenant's raw Guid. This is
        // read back inside TenantAwareClientService.GetClientRegistrationByIdAsync,
        // which builds the actual OpenIddictClientRegistration (issuer, client
        // id/secret, redirect URI) on-the-fly for that tenant.
        var challengeProperties = new AuthenticationProperties
        {
            // Preserved through the whole external round-trip; the
            // /callback/login/external handler reads this back once it has
            // built our own Api session cookie for the federated user.
            RedirectUri = returnUrl,
            Items =
            {
                [OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreConstants.Properties.RegistrationId]
                    = tenantId.Value.ToString(),
            },
        };

        return Results.Challenge(
            challengeProperties,
            [OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]);
    }

    // No SSO configured — proceed to the local password step with the real,
    // resolved tenant (never the old hardcoded "demo" tenant).
    return Results.Content(
        BuildPasswordStepHtml(string.Empty, email, tenantId.Value, returnUrl),
        "text/html");
}).DisableAntiforgery();

// ── STEP 3 — POST /account/login/password : unchanged SHA256 + GetLoginContextQuery,
// now scoped to the tenant resolved in Step 2 instead of hardcoded "demo" ─────
app.MapPost("/account/login/password", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var password = form["password"].ToString();
    var returnUrl = form["returnUrl"].ToString();
    var tenantIdRaw = form["tenantId"].ToString();

    if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/connect/authorize"))
        returnUrl = "/";

    if (!Guid.TryParse(tenantIdRaw, out var tenantId))
    {
        // Tampered or missing hidden field — restart at Step 1 rather than guess.
        return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl) +
            "&error=" + Uri.EscapeDataString("Session expired. Please sign in again."));
    }

    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var tenant = await tenantStore.FindByIdAsync(
        new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId),
        ctx.RequestAborted);

    if (tenant is null)
    {
        return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl) +
            "&error=" + Uri.EscapeDataString("Invalid email or password."));
    }

    var tenantContext = ctx.RequestServices.GetRequiredService<TenantContext>();
    tenantContext.Resolve(
        new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId),
        tenant.Slug);

    // Hash password — must match AdminUserSeeder.HashPassword (SHA256)
    var passwordHash = Convert.ToBase64String(
        System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(password)));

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

    if (loginCtx.MustChangePassword)
    {
        return Results.Content(
            BuildChangePasswordStepHtml(string.Empty, email, tenantId, returnUrl),
            "text/html");
    }

    var buIdClaim = loginCtx.PrimaryBusinessUnitId != Guid.Empty
        ? loginCtx.PrimaryBusinessUnitId.ToString()
        : string.Empty;

    var claims = BuildLoginClaims(loginCtx, tenantId, tenant.Slug);

    var identity = new ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddictConstants.Claims.Name,
        ClaimTypes.Role);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        new AuthenticationProperties { IsPersistent = false });

    // ── Session L4 (continued) — Readonly tenant notice ──────────────────────
    // Deliberately AFTER SignInAsync, not a gate before it: per ITenantStore's
    // own contract, Readonly tenants "block writes only... reads and login
    // remain available" — this is informational, not a blocker. The user is
    // already fully signed in by this point; this only decides what the next
    // HTTP response looks like. No claims-building, no auth logic touched.
    //
    // Suspended tenants are NOT handled here — ITenantStore.FindByIdAsync
    // never returns a Suspended tenant (confirmed via its own doc comment:
    // "Suspended tenants do NOT resolve here"), so `tenant` above can only
    // ever be Active or Readonly at this point. Suspended-tenant messaging
    // is a separate, not-yet-built piece — see the L4 session notes; it
    // likely belongs in TenantResolutionMiddleware, not here, since that's
    // where Suspended tenants are actually intercepted (blocked before this
    // endpoint is ever reached). Do not assume this branch can be extended
    // to cover Suspended without confirming that file first.
    if (tenant.IsReadOnly)
    {
        return Results.Content(
            BuildReadOnlyNoticeHtml(returnUrl, tenant.CompanyName),
            "text/html");
    }

    return Results.Redirect(returnUrl);
})
.DisableAntiforgery();

// ── GET /account/login/change-password : renders the forced-change form ──
app.MapGet("/account/login/change-password", (HttpContext ctx) =>
{
    var email = ctx.Request.Query["email"].ToString();
    var tenantIdRaw = ctx.Request.Query["tenantId"].ToString();
    var returnUrl = ctx.Request.Query["returnUrl"].ToString();
    var error = ctx.Request.Query["error"].ToString();

    if (string.IsNullOrWhiteSpace(email) || !Guid.TryParse(tenantIdRaw, out var tenantId))
    {
        // Tampered or missing querystring — restart at Step 1 rather than guess.
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Session expired. Please sign in again."));
    }

    var errorHtml = string.IsNullOrEmpty(error)
        ? string.Empty
        : $"<p class=\"error\">{System.Net.WebUtility.HtmlEncode(error)}</p>";

    return Results.Content(
        BuildChangePasswordStepHtml(errorHtml, email, tenantId, returnUrl),
        "text/html");
});


// ── POST /account/login/change-password : verifies + changes + signs in ──
app.MapPost("/account/login/change-password", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var currentPassword = form["currentPassword"].ToString();
    var newPassword = form["newPassword"].ToString();
    var confirmPassword = form["confirmPassword"].ToString();
    var returnUrl = form["returnUrl"].ToString();
    var tenantIdRaw = form["tenantId"].ToString();

    if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/connect/authorize"))
        returnUrl = "/";

    if (!Guid.TryParse(tenantIdRaw, out var tenantId))
    {
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Session expired. Please sign in again."));
    }

    string RedirectBackWithError(string message) =>
        "/account/login/change-password?email=" + Uri.EscapeDataString(email) +
        "&tenantId=" + tenantId +
        "&returnUrl=" + Uri.EscapeDataString(returnUrl) +
        "&error=" + Uri.EscapeDataString(message);

    if (string.IsNullOrWhiteSpace(newPassword))
        return Results.Redirect(RedirectBackWithError("New password is required."));

    // Minimal validation only — no password-strength policy exists anywhere
    // else in this codebase that I've seen, so none is invented here. If a
    // real strength policy is wanted (length/complexity/breach-list check),
    // that's a deliberate follow-up decision, not something to guess into
    // existence in a styling-adjacent session.
    if (newPassword != confirmPassword)
        return Results.Redirect(RedirectBackWithError("New passwords do not match."));

    var mediator = ctx.RequestServices.GetRequiredService<IMediator>();

    try
    {
        await mediator.Send(
            new ForcedPasswordChangeCommand(tenantId, email, currentPassword, newPassword),
            ctx.RequestAborted);
    }
    catch (InvalidOperationException ex)
    {
        // ForcedPasswordChangeHandler throws this for both "user not found"
        // and "wrong current password" — same generic message either way,
        // by design (see ForcedPasswordChangeCommand.cs's own doc comment).
        return Results.Redirect(RedirectBackWithError(ex.Message));
    }

    // Password changed successfully — re-resolve login context with the NEW
    // password hash to get a fresh (MustChangePassword: false) DTO, then
    // proceed exactly as /account/login/password's normal success path does.
    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var tenant = await tenantStore.FindByIdAsync(
        new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId),
        ctx.RequestAborted);

    if (tenant is null)
    {
        // Shouldn't happen — tenant existed moments ago in the original
        // /account/login/password call that got us here — but fail safe.
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Invalid email or password."));
    }

    var newPasswordHash = Convert.ToBase64String(
        System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(newPassword)));

    var loginCtx = await mediator.Send(
        new GetLoginContextQuery(email, newPasswordHash, tenantId),
        ctx.RequestAborted);

    if (loginCtx is null)
    {
        // Also shouldn't happen — we just set this exact password — but
        // fail safe rather than throw.
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Invalid email or password."));
    }

    var claims = BuildLoginClaims(loginCtx, tenantId, tenant.Slug);
    var identity = new System.Security.Claims.ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddictConstants.Claims.Name,
        System.Security.Claims.ClaimTypes.Role);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new System.Security.Claims.ClaimsPrincipal(identity),
        new AuthenticationProperties { IsPersistent = false });

    return Results.Redirect(returnUrl);
})
.DisableAntiforgery();

// ── GET/POST /callback/login/external — external IdP redirects back here ────
// TenantAwareClientService sets this exact path as the OpenIddictClientRegistration's
// RedirectUri (see Auth/TenantAwareClientService.cs). By the time control reaches
// here, OpenIddict.Client has already validated the external IdP's response —
// this handler's only job is to map that federated identity onto our own Api
// session cookie, using the SAME claim-resolution logic as local login
// (LoginContextResolver, shared via GetLoginContextByEmailQuery).
app.MapMethods("/callback/login/external", ["GET", "POST"], async (HttpContext ctx) =>
{
    var externalResult = await ctx.AuthenticateAsync(
        OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreDefaults.AuthenticationScheme);

    if (!externalResult.Succeeded || externalResult.Principal is null)
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("External sign-in failed. Please try again."));

    // The tenant Guid we set as RegistrationId on the original challenge
    // (see /account/login/identify) survives the round-trip in Properties.Items.
    //var registrationId = externalResult.Properties?.Items.GetValueOrDefault(
    //    OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreConstants.Properties.RegistrationId);
    var registrationId = externalResult.Properties?.Items != null &&
                     externalResult.Properties.Items.TryGetValue(
                         OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreConstants.Properties.RegistrationId,
                         out var regId) ? regId : null;


    if (!Guid.TryParse(registrationId, out var tenantId))
    {
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Session expired. Please sign in again."));
    }

    var externalEmail = externalResult.Principal.FindFirstValue(OpenIddictConstants.Claims.Email)
                     ?? externalResult.Principal.FindFirstValue(ClaimTypes.Email);

    if (string.IsNullOrWhiteSpace(externalEmail))
    {
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("The identity provider did not return an email address."));
    }

    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var tenant = await tenantStore.FindByIdAsync(
        new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId),
        ctx.RequestAborted);

    if (tenant is null)
    {
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Invalid email or password."));
    }

    var mediator = ctx.RequestServices.GetRequiredService<IMediator>();
    var loginCtx = await mediator.Send(
        new GetLoginContextByEmailQuery(externalEmail, tenantId), ctx.RequestAborted);

    if (loginCtx is null)
    {
        // Deliberately NOT the same generic "invalid email or password" message
        // as local login — a real SSO user with no matching internal account
        // is a distinct, expected admin-facing scenario (provisioning gap),
        // not a credential-guessing attempt to obscure.
        return Results.Redirect("/account/login?error=" + Uri.EscapeDataString(
            "This account is not authorised to sign in to this organisation. Contact your administrator."));
    }

    var claims = BuildLoginClaims(loginCtx, tenantId, tenant.Slug);

    var identity = new ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddictConstants.Claims.Name,
        ClaimTypes.Role);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        new AuthenticationProperties { IsPersistent = false });

    var returnUrl = externalResult.Properties?.RedirectUri;
    return Results.Redirect(string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl);
});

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

// ── BuildLoginClaims — shared by local password login and SSO callback ──────
// Single place where the LoginContextDto (however it was obtained — password
// verified or externally federated) becomes the actual cookie claim set.
// Local login and SSO login MUST produce identical claim shapes; this is why
// both call this instead of building claims inline.
static List<Claim> BuildLoginClaims(LoginContextDto loginCtx, Guid tenantId, string tenantSlug)
{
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
        new("theme",       loginCtx.ThemePreference ?? string.Empty),
    };

    foreach (var roleName in loginCtx.RoleNames)
        claims.Add(new Claim(ClaimTypes.Role, roleName));

    return claims;
}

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

    identity.AddClaim(Dest("theme", Val("theme"),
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


// ── BuildEmailStepHtml — Step 1 ───────────────────────────────────────────────
static string BuildEmailStepHtml(string errorHtml, string returnUrl)
{
    var css = LoginCss.Value;

    return "<!DOCTYPE html><html lang=\"en\"><head>" +
           "<meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>" +
           "<title>ClarionSuite \u2014 Sign In</title>" +
           $"<style>{css}</style></head><body>{LoginBanner.Html}<div class=\"card\">" +
           "<div class=\"subtitle\">Sign in to continue</div>" +
           errorHtml +
           "<form method=\"post\" action=\"/account/login/identify\">" +
           $"<input type=\"hidden\" name=\"returnUrl\" value=\"{System.Net.WebUtility.HtmlEncode(returnUrl)}\"/>" +
           "<label for=\"email\">Email address</label>" +
           "<input id=\"email\" name=\"email\" type=\"email\" autocomplete=\"email\" required autofocus placeholder=\"you@company.com\"/>" +
           "<button type=\"submit\">Continue</button>" +
           "</form></div></body></html>";
}

// ── BuildPasswordStepHtml — Step 2 (only reached when the tenant has no SSO) ─
static string BuildPasswordStepHtml(string errorHtml, string email, Guid tenantId, string returnUrl)
{
    var css = LoginCss.Value;

    return "<!DOCTYPE html><html lang=\"en\"><head>" +
           "<meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>" +
           "<title>ClarionSuite \u2014 Sign In</title>" +
           $"<style>{css}</style></head><body>{LoginBanner.Html}<div class=\"card\">" +
           $"<div class=\"subtitle\">Signing in as {System.Net.WebUtility.HtmlEncode(email)}</div>" +
           errorHtml +
           "<form method=\"post\" action=\"/account/login/password\">" +
           $"<input type=\"hidden\" name=\"returnUrl\" value=\"{System.Net.WebUtility.HtmlEncode(returnUrl)}\"/>" +
           $"<input type=\"hidden\" name=\"email\" value=\"{System.Net.WebUtility.HtmlEncode(email)}\"/>" +
           $"<input type=\"hidden\" name=\"tenantId\" value=\"{tenantId}\"/>" +
           "<label for=\"password\">Password</label>" +
           "<input id=\"password\" name=\"password\" type=\"password\" autocomplete=\"current-password\" required autofocus placeholder=\"\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\"/>" +
           "<button type=\"submit\">Sign in</button>" +
           "</form></div></body></html>";
}


static string BuildChangePasswordStepHtml(string errorHtml, string email, Guid tenantId, string returnUrl)
{
    var css = LoginCss.Value;

    return "<!DOCTYPE html><html lang=\"en\"><head>" +
           "<meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>" +
           "<title>ClarionSuite \u2014 Change Your Password</title>" +
           $"<style>{css}</style></head><body>{LoginBanner.Html}<div class=\"card\">" +
           $"<div class=\"subtitle\">For security, {System.Net.WebUtility.HtmlEncode(email)} must set a new password before continuing.</div>" +
           errorHtml +
           "<form method=\"post\" action=\"/account/login/change-password\">" +
           $"<input type=\"hidden\" name=\"email\" value=\"{System.Net.WebUtility.HtmlEncode(email)}\"/>" +
           $"<input type=\"hidden\" name=\"tenantId\" value=\"{tenantId}\"/>" +
           $"<input type=\"hidden\" name=\"returnUrl\" value=\"{System.Net.WebUtility.HtmlEncode(returnUrl)}\"/>" +
           "<label for=\"currentPassword\">Current password</label>" +
           "<input id=\"currentPassword\" name=\"currentPassword\" type=\"password\" autocomplete=\"current-password\" required autofocus placeholder=\"\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\"/>" +
           "<label for=\"newPassword\">New password</label>" +
           "<input id=\"newPassword\" name=\"newPassword\" type=\"password\" autocomplete=\"new-password\" required placeholder=\"\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\"/>" +
           "<label for=\"confirmPassword\">Confirm new password</label>" +
           "<input id=\"confirmPassword\" name=\"confirmPassword\" type=\"password\" autocomplete=\"new-password\" required placeholder=\"\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\"/>" +
           "<button type=\"submit\">Set new password</button>" +
           "</form></div></body></html>";
}

// ── Session L4 (continued) — Readonly tenant notice, shown AFTER sign-in ──
//
// NOT a form, NOT a gate — the user is already authenticated by the time
// this renders (see the call site in POST /account/login/password, after
// SignInAsync). This is purely informational: "you're in, but writes are
// disabled tenant-wide right now." A single link continues to the original
// returnUrl exactly as the normal success path would have redirected to
// directly — this screen just interposes one extra, explicit step so the
// read-only state isn't a silent surprise discovered later inside the app.
//
// Does NOT handle Suspended tenants — see the doc comment at the call site.
static string BuildReadOnlyNoticeHtml(string returnUrl, string companyName)
{
    var css = LoginCss.Value;
    var safeReturnUrl = System.Net.WebUtility.HtmlEncode(returnUrl);
    var safeCompanyName = System.Net.WebUtility.HtmlEncode(companyName);

    return "<!DOCTYPE html><html lang=\"en\"><head>" +
           "<meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>" +
           "<title>ClarionSuite \u2014 Read-Only Workspace</title>" +
           $"<style>{css}</style></head><body>{LoginBanner.Html}<div class=\"card\">" +
           $"<div class=\"subtitle\"><strong>{safeCompanyName}</strong> is currently in read-only mode. " +
           "You can sign in and view data as usual, but changes can't be saved until read-only mode is lifted.</div>" +
           $"<a class=\"continue-link\" href=\"{safeReturnUrl}\">Continue to ClarionSuite &rarr;</a>" +
           "</div></body></html>";
}

// ── LoginCss / LoginBanner — UNCHANGED from Session L1, included for completeness only ──

file static class LoginCss
{
    public static readonly string Value = $$"""
        *, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }
 
        body {
            font-family: {{BrandTokens.FontFamily}};
            background: {{BrandTokens.PrimaryBase}};
            color: {{BrandTokens.TextOnDark}};
            display: flex;
            flex-direction: column;
            align-items: center;
            min-height: 100vh;
        }
 
        .cs-banner {
            width: 100%;
            display: flex;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            padding: 16px 16px;
            background: #000000; /* matches the PNG asset's own black background exactly,
                                     so the image blends seamlessly into a full-width strip
                                     instead of reading as a framed picture */
            box-sizing: border-box;
        }

        .cs-banner-logo {
            width: 100%;
            max-width: 320px;
            height: auto;
            display: block;
        }

        .cs-banner-caption {
            margin-top: 10px;
            font-size: 11px;
            font-weight: 500;
            letter-spacing: 0.08em;
            text-transform: uppercase;
            color: {{BrandTokens.TextSecondary}};
            text-align: center;
        }

        .card {
            background: {{BrandTokens.CardSurface}};
            border: 1px solid {{BrandTokens.BorderColor}};
            border-radius: 12px;
            padding: 40px 36px;
            width: 100%;
            max-width: 400px;
            margin: 0 auto 48px;
        }
 
        .subtitle {
            font-size: 14px;
            color: {{BrandTokens.TextSecondary}};
            margin-bottom: 24px;
            line-height: 1.5;
        }
 
        label {
            display: block;
            font-size: 13px;
            font-weight: 500;
            color: {{BrandTokens.TextSecondary}};
            margin-bottom: 6px;
        }
 
        input[type="email"],
        input[type="password"] {
            display: block;
            width: 100%;
            background: {{BrandTokens.PrimaryBase}};
            border: 1px solid {{BrandTokens.BorderColor}};
            border-radius: 8px;
            padding: 11px 14px;
            font-size: 14px;
            color: {{BrandTokens.TextOnDark}};
            margin-bottom: 18px;
            outline: none;
            transition: border-color .15s ease;
        }
 
        input:focus {
            border-color: {{BrandTokens.Accent}};
        }
 
        button[type="submit"] {
            width: 100%;
            background: {{BrandTokens.Accent}};
            color: #ffffff;
            border: none;
            border-radius: 8px;
            padding: 12px;
            font-size: 14px;
            font-weight: 600;
            cursor: pointer;
            transition: background .15s ease;
        }
 
        button[type="submit"]:hover {
            background: {{BrandTokens.AccentHover}};
        }
 
        .error {
            /* Renamed from .error-banner — the actual markup (GET
               /account/login, Program.cs line ~424-426) renders
               <p class="error">, not "error-banner". The old selector
               never matched anything and was dead CSS. */
            background: {{BrandTokens.DangerBg}};
            border: 1px solid {{BrandTokens.DangerBorder}};
            border-radius: 8px;
            color: {{BrandTokens.Danger}};
            font-size: 13px;
            padding: 10px 14px;
            margin-bottom: 18px;
            line-height: 1.4;
        }
 
        .secondary-action {
            margin-top: 20px;
            text-align: center;
            font-size: 13px;
            color: {{BrandTokens.TextSecondary}};
        }
 
        .secondary-action a {
            color: {{BrandTokens.Accent}};
            text-decoration: underline dotted;
        }
 
        .secondary-action a:hover {
            color: {{BrandTokens.AccentHover}};
        }
        """;
}

/// <summary>
/// Renders the top banner used by both login-flow screens (and reusable by
/// the workspace picker, though that screen currently has its own inline
/// copy — see Workspace.cshtml's updated markup for the equivalent Razor
/// version of this same fallback chain).
///
/// Fallback chain, in order:
///   1. &lt;img&gt; pointed at BrandTokens.DefaultBannerPath, served via
///      app.UseStaticFiles() from wwwroot/branding/ClarionSuite CRM Logo cva.png.
///   2. On load failure (missing file, misconfigured static-file middleware,
///      ops mid-swap of the asset) — onerror swaps in an inline embedded SVG
///      text wordmark, so the banner NEVER shows a broken-image icon.
///
/// Per-tenant banner resolution is explicitly NOT implemented here — see
/// BrandTokens.DefaultBannerPath's doc comment for that future extension
/// point. This always renders the single default path.
/// </summary>



file static class LoginBanner
{
    public static string Html => $"""
        <div class="cs-banner">
          <img src="{BrandTokens.DefaultBannerPath}"
               alt="ClarionSuite"
               class="cs-banner-logo"
               onerror="this.onerror=null;this.replaceWith(document.getElementById('cs-banner-fallback').content.cloneNode(true));" />
          <template id="cs-banner-fallback">
            <svg class="cs-banner-logo" viewBox="0 0 240 40" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="ClarionSuite">
              <text x="0" y="28" font-family="Roboto, sans-serif" font-size="26" font-weight="700" fill="{BrandTokens.TextOnDark}">Clarion<tspan fill="{BrandTokens.Accent}">Suite</tspan></text>
            </svg>
          </template>
          <p class="cs-banner-caption">Branding zone &mdash; swappable per tenant</p>
        </div>
        """;
}


// ── TenantQuotaContext ────────────────────────────────────────────────────────
// Session 6 — scoped, populated once per request by the middleware above.
// Exists purely so the rate limiter's synchronous partition factory has a
// synchronous read, instead of blocking on a DB call inline.
public sealed class TenantQuotaContext
{
    public int? ApiRateLimitPerMinute { get; set; }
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
                    // NOTE (Session 5): Password grant is no longer used by Web —
                    // it's kept here only because OpenIddictSeeder is idempotent
                    // (create-if-missing) and won't retroactively update an
                    // already-seeded application row. Harmless to leave enabled;
                    // remove on a fresh environment or via a manual app update.
                    OpenIddictConstants.Permissions.GrantTypes.Password,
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
                    OpenIddictConstants.Permissions.GrantTypes.Password,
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