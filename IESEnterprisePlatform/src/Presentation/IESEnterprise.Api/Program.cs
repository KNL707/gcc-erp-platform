using DocumentFormat.OpenXml.Office2016.Drawing.ChartDrawing;
using FluentValidation;
using IESEnterprise.ActivityLog.Infrastructure.DependencyInjection;
using IESEnterprise.AiOrchestration.Infrastructure.DependencyInjection;
using IESEnterprise.Api.Auth;
using IESEnterprise.Api.Endpoints;
using IESEnterprise.Api.Infrastructure;
using IESEnterprise.Api.Messaging;
using IESEnterprise.Api.Seed;
using IESEnterprise.Api.Services.Ai;
using IESEnterprise.AuditLog.Infrastructure.DependencyInjection;
using IESEnterprise.AuditLog.Infrastructure.Messaging;
using IESEnterprise.CampaignManagement.Infrastructure.DependencyInjection;
using IESEnterprise.CampaignManagement.Infrastructure.Endpoints;
using IESEnterprise.CampaignManagement.Infrastructure.Messaging;
using IESEnterprise.CustomerRelationship.Application.Services;
using IESEnterprise.CustomerRelationship.Infrastructure.DependencyInjection;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.EnterpriseStructure.Infrastructure.Extensions;
using IESEnterprise.FinancialLedger.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Application.Commands;
using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.Platform.Provisioning.Application.Queries;
using IESEnterprise.Platform.Provisioning.Infrastructure;
using IESEnterprise.Platform.Provisioning.Infrastructure.Archival;
using IESEnterprise.Platform.Provisioning.Infrastructure.DependencyInjection;
using IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Outbox;
using IESEnterprise.Reporting;
using IESEnterprise.Reporting.Abstractions;
using IESEnterprise.Reporting.Campaign;
using IESEnterprise.Reporting.Composite;
using IESEnterprise.Reporting.Crm;
using IESEnterprise.Reporting.Enterprise;
using IESEnterprise.Reporting.Infrastructure;
using IESEnterprise.Reporting.Ops;
using IESEnterprise.Reporting.Sales;
using IESEnterprise.Reporting.Security;
using IESEnterprise.SalesManagement.Infrastructure.DependencyInjection;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Application.Queries;
using IESEnterprise.SecurityAndAccess.Infrastructure.DependencyInjection;
using IESEnterprise.SecurityAndAccess.Infrastructure.Services;
using IESEnterprise.WhatsAppGateway.Infrastructure.DependencyInjection;
using MassTransit;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Polly;
using System.Security.Claims;
using System.Threading.RateLimiting;



var builder = WebApplication.CreateBuilder(args);
// ── Data Protection ─────────────────────────────────────────────────────────
// Persist keys to the dpkeys volume so cookies survive container restarts.
// Defaults to /home/app/.aspnet/DataProtection-Keys (standard for non-root 'app' user).
// Override via DP_KEYS_PATH env var in compose if your Dockerfile uses a different path.
var dpKeysPath = builder.Configuration["DP_KEYS_PATH"] ?? "/home/app/.aspnet/DataProtection-Keys";
Directory.CreateDirectory(dpKeysPath); // Ensure directory exists

builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dpKeysPath))
    .SetApplicationName("IESEnterprisePlatform"); // Shared across all instances
builder.AddServiceDefaults();
builder.Services.AddMultitenancy();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddScoped<IOutboxDispatcher, MassTransitOutboxDispatcher>();
builder.Services.AddMemoryCache();
builder.Services.AddWhatsAppDistributedCache(builder.Configuration); // TPL-2
// Reporting (RPT-C)
builder.Services.AddReporting();
builder.Services.AddReportingInfrastructure();
builder.Services.AddReport<CrmLeadPipelineDefinition, CrmLeadPipelineHandler>();
builder.Services.AddReport<CrmOpportunityPipelineDefinition, CrmOpportunityPipelineHandler>();
builder.Services.AddReport<CrmLeadConversionDefinition, CrmLeadConversionHandler>();
builder.Services.AddReport<CampaignPerformanceDefinition, CampaignPerformanceHandler>();
builder.Services.AddReport<SalesQuoteRegisterDefinition, SalesQuoteRegisterHandler>();
builder.Services.AddReport<SalesQuoteWinRateDefinition, SalesQuoteWinRateHandler>();
builder.Services.AddReport<SecurityRoleAssignmentMatrixDefinition, SecurityRoleAssignmentMatrixHandler>();
builder.Services.AddReport<SecurityUserDirectoryDefinition, SecurityUserDirectoryHandler>();
builder.Services.AddReport<OpsAuditActivityDefinition, OpsAuditActivityHandler>();
builder.Services.AddReport<EnterpriseBuDirectoryDefinition, EnterpriseBuDirectoryHandler>();
builder.Services.AddReport<CrmStalledLeadsDefinition, CrmStalledLeadsHandler>();
builder.Services.AddReport<CrmOpportunityWonLostDefinition, CrmOpportunityWonLostHandler>();
builder.Services.AddReport<SecurityRolePermissionsDefinition, SecurityRolePermissionsHandler>();
builder.Services.AddReport<CampaignSendAttemptLogDefinition, CampaignSendAttemptLogHandler>();
builder.Services.AddReport<CampaignResponseToLeadDefinition, CampaignResponseToLeadHandler>();
builder.Services.AddReport<CompositeMyTasksDefinition, CompositeMyTasksHandler>();
builder.Services.AddReport<CompositeRepActivityDefinition, CompositeRepActivityHandler>();
builder.Services.AddReport<CompositeAccountActivityDefinition, CompositeAccountActivityHandler>();
builder.Services.AddReport<SalesPriceBookEntriesDefinition, SalesPriceBookEntriesHandler>();
builder.Services.AddReport<SalesTerritoryCoverageDefinition, SalesTerritoryCoverageHandler>();
builder.Services.AddReport<CompositeTeamPerformanceDefinition, CompositeTeamPerformanceHandler>();
builder.Services.AddHealthChecks();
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
        typeof(IESEnterprise.CampaignManagement.Application.Commands.CreateCampaignSegmentCommand).Assembly,
        typeof(IESEnterprise.ActivityLog.Application.Queries.GetMyOpenTasksQuery).Assembly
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
builder.Services.AddAuditLog(builder.Configuration);
builder.Services.AddActivityLog(builder.Configuration);
builder.Services.AddWhatsAppGateway();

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
    x.AddConsumer<LeadFitScoreEnrichmentConsumer>();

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
builder.Services.AddAiOrchestration(builder.Configuration);


// ── AI Framework (F1/F2) — Api-side registration ────────────────────────
// Mirrors Web/Program.cs's block. Needed because A2's consumer and AG3's
// handler both run under Api's MediatR/MassTransit host, not Web's Blazor
// circuit — AiProviderFallbackChain was previously only wired in Web.
builder.Services.AddScoped<IAiCompletionService, OllamaCompletionService>();
// P1-12 (Ollama-only decision): an external provider is registered ONLY when explicitly enabled.
// A stray Ai:AnthropicApiKey must never activate Claude on its own. Default: off.
if (builder.Configuration.GetValue<bool>("Ai:ExternalProvidersEnabled")
    && !string.IsNullOrWhiteSpace(builder.Configuration["Ai:AnthropicApiKey"]))
{
    builder.Services.AddScoped<IAiCompletionService, ClaudeCompletionService>();
}
// P1-03: authoritative tenant AI settings (kill switch) consulted by AiProviderFallbackChain on every call.
builder.Services.AddScoped<IESEnterprise.Platform.AiFramework.Services.Ai.ITenantAiSettingsProvider,
    IESEnterprise.Api.Ai.RepositoryTenantAiSettingsProvider>();
// P1-02: stored requester credentials are encrypted and time-limited (Data Protection).
builder.Services.AddSingleton<IESEnterprise.AiOrchestration.Application.Ports.IRunCredentialProtector,
    IESEnterprise.Api.Ai.DataProtectionRunCredentialProtector>();
// Per-user limit on the AI-call audit endpoint.
builder.Services.AddSingleton<IESEnterprise.Api.Ai.AiAuditRateLimiter>();
builder.Services.AddScoped<IAiCallAuditSink, AiCallAuditSink>();
builder.Services.AddScoped<AiProviderFallbackChain>();
builder.Services.AddScoped<ILeadScoreNarrationService, LeadScoreNarrationService>();
builder.Services.AddScoped<ILeadScoringService, LeadScoringService>();

builder.Services.AddHttpClient("ollama", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Ai:OllamaBaseUrl"] ?? "http://localhost:11434");
    c.Timeout = TimeSpan.FromMinutes(10);
})
#pragma warning disable EXTEXP0001
.RemoveAllResilienceHandlers()
#pragma warning restore EXTEXP0001
.AddResilienceHandler("ollama-isolated-pipeline", p => p.AddTimeout(TimeSpan.FromMinutes(7)));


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
        //
        // IMPORTANT (confirmed this session): there is no platform-wide/shared
        // IdP registration here. Every tenant's SSO uses its own dynamically
        // built Issuer/ClientId/ClientSecret via TenantAwareClientService
        // (Approach A, below). This means SSO login is and must remain
        // EMAIL-FIRST — the tenant has to be resolved (from the email the
        // user types) BEFORE a Challenge can be issued, because there is no
        // single IdP to challenge against without knowing which tenant's
        // registration to use. Do not build an "SSO button with no email
        // typed yet" flow against this registration — it cannot work; that
        // would require a separate, non-tenant-scoped client registration
        // that does not exist in this codebase.
        options.AllowAuthorizationCodeFlow();

        // REQUIRED — OpenIddictClientConfiguration.PostConfigure validates this
        // eagerly at startup and refuses to start without it once
        // AllowAuthorizationCodeFlow() is set. This was missing; it's why the
        // host crashed on "The redirection endpoint must be enabled..." the
        // moment AuthenticationSchemeProvider got constructed. The route
        // itself already exists — see /callback/login/external mapped below
        // — this just tells OpenIddict.Client that route is the redirection
        // endpoint. Static because the redirect path itself doesn't vary per
        // tenant, only the per-tenant Issuer/ClientId/ClientSecret built
        // dynamically by TenantAwareClientService (Approach A) do.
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
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddict.Validation.AspNetCore.OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
    .RequireAuthenticatedUser()
    .Build();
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

// Maps any *DomainException (CrmDomainException, SalesDomainException, etc.)
// to 400 instead of letting it fall through as an unhandled 500. Without
// this, a deterministic validation failure (e.g. MarkOpportunityWon's
// missing-document stage-gate) was retried 4x by the "api" client's Polly
// pipeline and tripped the circuit breaker on a failure that could never
// succeed on retry.
app.UseExceptionHandler(exceptionApp => exceptionApp.Run(async context =>
{
    var ex = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;

    if (ex is not null && ex.GetType().Name.EndsWith("DomainException", StringComparison.Ordinal))
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(new { title = "Business rule violation", status = 400, detail = ex.Message });
        return;
    }

    context.RequestServices.GetRequiredService<ILoggerFactory>()
        .CreateLogger("GlobalExceptionHandler")
        .LogError(ex, "Unhandled exception on {Path}", context.Request.Path);

    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    context.Response.ContentType = "application/problem+json";
    await context.Response.WriteAsJsonAsync(new { title = "An unexpected error occurred", status = 500 });
}));

app.UseStaticFiles();

var forwardedHeaderOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
// ngrok's forwarding source isn't a fixed known proxy IP, so trust is opened
// up for local tunnel testing. TIGHTEN THIS for real production — restrict
// KnownProxies/KnownNetworks to your actual load balancer/reverse proxy.

forwardedHeaderOptions.KnownProxies.Clear();

app.UseForwardedHeaders(forwardedHeaderOptions);

app.UseHttpsRedirection(); // must come AFTER UseForwardedHeaders

var seederLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("AdminUserSeeder");
await AdminUserSeeder.SeedAsync(app.Services, seederLogger);

//app.UseMiddleware<IESEnterprise.Platform.Multitenancy.TenantResolutionMiddleware>();
// TODO before re-enabling: add "/track" to TenantResolutionMiddleware's
// ExcludedPathPrefixes. The email open-tracking pixel (EmailTrackingEndpoints.cs)
// is hit anonymously by the recipient's mail client with no tenant-slug
// header — it carries the tenant slug only in the URL path itself, which this
// middleware won't read. Same failure class already hit once with
// /api/access-requests silently redirecting to /workspace.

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
        && !ctx.Request.Path.StartsWithSegments("/account")
        && !ctx.Request.Path.StartsWithSegments("/api/whatsapp/webhook"),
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
app.MapEmailTrackingEndpoints(); 
app.MapCrmEndpoints();
app.MapCrmAiEndpoints();
app.MapAiSettingsEndpoints();
app.MapAiTelemetryFeedbackEndpoints();
app.MapActivityEndpoints();
app.MapWhatsAppWebhookEndpoints();
app.MapWhatsAppConfigEndpoints();
app.MapGlobalSearchEndpoints();
app.MapSalesEndpoints();
app.MapProductCatalogEndpoints();
app.MapSecurityEndpoints();
app.MapWorkspaceLookupEndpoints();
app.MapAccessRequestEndpoints();
app.MapAiWorkflowEndpoints();
app.MapAiStatusEndpoints();
app.MapAiAuditEndpoints();
app.MapWhatsAppUnmatchedEndpoints();
app.MapReportEndpoints();

// ── GET /connect/authorize ────────────────────────────────────────────────────
app.MapGet("/connect/authorize", async (HttpContext ctx) =>
{
    var result = await ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    if (result.Succeeded)
        return await CompleteAuthorizationAsync(ctx);

    var returnUrl = "/connect/authorize" + ctx.Request.QueryString.ToString();
    return Results.Redirect("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
});

// Standard health endpoint for Docker Compose / K8s probes
app.MapHealthChecks("/health");

// ══════════════════════════════════════════════════════════════════════════
// COMBINED LOGIN FLOW — rebuilt this session
//
// Replaces the old two-full-page-redirect sequence (GET /account/login →
// POST /account/login/identify → separate password page) with a single
// page that reveals/hides sections via fetch(), matching the approved
// ClarionSphere mockup. Flow:
//
//   1. GET  /account/login            → renders the one combined page
//   2. POST /account/login/check      → fetch()'d as the user finishes
//                                        typing their email (on blur).
//                                        Returns one of: password | sso |
//                                        picker | error. Rate-limited —
//                                        this is the same sensitive
//                                        cross-tenant lookup as
//                                        /account/find-workspaces and
//                                        carries the same protection.
//   3a. picker  → inline buttons render in the same card (no modal, no
//                 new page — confirmed this session). Clicking one
//                 re-calls /account/login/check with that tenant's slug,
//                 which then resolves to password or sso for real.
//   3b. sso     → password/email fields are hidden entirely (confirmed:
//                 SSO tenants show no local password box). Full-page GET
//                 to /account/login/sso-redirect performs the actual
//                 OpenIddict Challenge — this cannot happen inside a
//                 fetch() response, browser must navigate away for real.
//   3c. password→ password field reveals, focus moves there (confirmed:
//                 no re-typing email once a tenant/picker choice is
//                 resolved), Remember Me checkbox is available, real
//                 <form> POST to /account/login/password proceeds exactly
//                 as before.
//
// SSO IS EMAIL-FIRST BY ARCHITECTURE, NOT BY UI PREFERENCE — see the long
// comment on AddClient() above. There is no tenant-agnostic IdP to
// challenge against, so there is no way to resolve a Challenge target
// without an email. The visible "Sign in with SSO" button (added to match
// the split-screen mockup) does NOT bypass this — it re-triggers the same
// email-driven /account/login/check flow used by the blur handler (see
// the button's click listener in BuildLoginPageHtml's script), and shows
// the standard email-required error if the field is still empty. There is
// still no "SSO with no email typed" path in this codebase; building one
// would require a separate, non-tenant-scoped client registration that
// does not exist here.
// ══════════════════════════════════════════════════════════════════════════

// ── GET /account/login — the one combined page ───────────────────────────
app.MapGet("/account/login", (HttpContext ctx) =>
{
    var returnUrl = ctx.Request.Query["returnUrl"].ToString();
    return Results.Content(BuildLoginPageHtml(returnUrl), "text/html");
});

// ── POST /account/login/check — fetch()'d, decides what the page shows ───
app.MapPost("/account/login/check", async (HttpContext ctx, LoginCheckRequest req, IMediator mediator) =>
{
    var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
    var returnUrl = string.IsNullOrWhiteSpace(req.ReturnUrl) || !req.ReturnUrl.StartsWith("/connect/authorize")
        ? "/" : req.ReturnUrl;

    if (string.IsNullOrWhiteSpace(email))
        return Results.Ok(new LoginCheckResponse("error", Message: "Email is required."));

    // Same directory-backed, pre-auth cross-tenant lookup used by
    // /account/find-workspaces — see WorkspaceLookupEndpoints.cs. Deliberately
    // the SAME disclosure posture as that endpoint (Decision: Option 1 —
    // always show matching workspace names, never a generic failure for the
    // ">1 match" case). This was previously inconsistent (this endpoint used
    // to collapse >1 matches into a generic "invalid" error while
    // /account/find-workspaces always disclosed) — now reconciled to one
    // posture across both callers of FindWorkspacesForEmailQuery.
    var workspaces = await mediator.Send(new FindWorkspacesForEmailQuery(email), ctx.RequestAborted);

    // If the client already told us which tenant (user picked it from the
    // inline picker), narrow to that one instead of re-resolving from scratch.
    if (!string.IsNullOrWhiteSpace(req.TenantSlug))
        workspaces = workspaces.Where(w => w.TenantSlug == req.TenantSlug).ToList();

    if (workspaces.Count == 0)
        return Results.Ok(new LoginCheckResponse("error", Message: "Invalid email or password."));

    if (workspaces.Count > 1)
    {
        var list = workspaces
            .Select(w => new WorkspaceOption(w.TenantSlug, w.CompanyName))
            .ToList();
        return Results.Ok(new LoginCheckResponse("picker", Email: email, Workspaces: list));
    }

    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var tenant = await tenantStore.FindBySlugAsync(workspaces[0].TenantSlug, ctx.RequestAborted);

    if (tenant is null)
        return Results.Ok(new LoginCheckResponse("error", Message: "Invalid email or password."));

    var sso = await mediator.Send(new GetTenantSsoConfigQuery(tenant.TenantId.Value), ctx.RequestAborted);

    if (sso is not null)
    {
        var ssoUrl = "/account/login/sso-redirect?tenantId=" + tenant.TenantId.Value +
                     "&returnUrl=" + Uri.EscapeDataString(returnUrl);
        return Results.Ok(new LoginCheckResponse("sso", Email: email, RedirectUrl: ssoUrl));
    }

    return Results.Ok(new LoginCheckResponse(
        "password",
        Email: email,
        TenantId: tenant.TenantId.Value,
        TenantName: tenant.CompanyName));
})
.RequireRateLimiting("WorkspaceLookup")
.AllowAnonymous()
.DisableAntiforgery();

// ── GET /account/login/sso-redirect — full-page nav, real Challenge ──────
// Split from /account/login/check because Results.Challenge cannot be
// returned as a fetch() JSON response — the browser has to actually
// navigate for the OpenIddict handshake to happen.
app.MapGet("/account/login/sso-redirect", (HttpContext ctx, Guid tenantId, string returnUrl) =>
{
    var challengeProperties = new AuthenticationProperties
    {
        RedirectUri = string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl,
        Items =
        {
            [OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreConstants.Properties.RegistrationId]
                = tenantId.ToString(),
        },
    };

    return Results.Challenge(
        challengeProperties,
        [OpenIddict.Client.AspNetCore.OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]);
}).AllowAnonymous();


// ── POST /account/login/password — unchanged SHA256 + GetLoginContextQuery,
// now with Remember Me wired to IsPersistent + explicit ExpiresUtc ──────────
app.MapPost("/account/login/password", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var password = form["password"].ToString();
    var returnUrl = form["returnUrl"].ToString();
    var tenantIdRaw = form["tenantId"].ToString();
    var rememberMe = form["rememberMe"].ToString() == "on";

    if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/connect/authorize"))
        returnUrl = "/";

    if (!Guid.TryParse(tenantIdRaw, out var tenantId))
    {
        // Tampered or missing hidden field — restart at Step 1 rather than guess.
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Session expired. Please sign in again."));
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
            "/account/login?error=" + Uri.EscapeDataString("Invalid email or password."));
    }

    if (loginCtx.MustChangePassword)
    {
        return Results.Content(
            BuildChangePasswordStepHtml(string.Empty, email, tenantId, returnUrl),
            "text/html");
    }

    var claims = BuildLoginClaims(loginCtx, tenantId, tenant.Slug);

    var identity = new ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme,
        OpenIddictConstants.Claims.Name,
        ClaimTypes.Role);

    // Remember Me: persists the cookie past browser close when checked.
    // Does NOT survive a server restart/deploy either way — OnValidatePrincipal
    // above rejects any cookie issued before serverStartTime regardless of
    // IsPersistent. Confirmed acceptable scope this session: "log in again
    // after a deploy is fine."
    var authProperties = new AuthenticationProperties { IsPersistent = rememberMe };
    if (rememberMe)
        authProperties.ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        authProperties);

    // ── Readonly tenant notice ────────────────────────────────────────────
    // Deliberately AFTER SignInAsync, not a gate before it: per ITenantStore's
    // own contract, Readonly tenants "block writes only... reads and login
    // remain available" — this is informational, not a blocker. The user is
    // already fully signed in by this point; this only decides what the next
    // HTTP response looks like. No claims-building, no auth logic touched.
    //
    // Suspended tenants are NOT handled here — ITenantStore.FindByIdAsync
    // never returns a Suspended tenant. Suspended-tenant messaging is a
    // separate, not-yet-built piece — see the L4 session notes.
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
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Session expired. Please sign in again."));
    }

    var errorHtml = string.IsNullOrEmpty(error)
        ? string.Empty
        : $"<p class=\"error\" style=\"display:block\">{System.Net.WebUtility.HtmlEncode(error)}</p>";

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

    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var tenantForResolve = await tenantStore.FindByIdAsync(
        new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId),
        ctx.RequestAborted);

    if (tenantForResolve is null)
    {
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Invalid email or password."));
    }

    var tenantContext = ctx.RequestServices.GetRequiredService<TenantContext>();
    tenantContext.Resolve(
        new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId),
        tenantForResolve.Slug);

    string RedirectBackWithError(string message) =>
        "/account/login/change-password?email=" + Uri.EscapeDataString(email) +
        "&tenantId=" + tenantId +
        "&returnUrl=" + Uri.EscapeDataString(returnUrl) +
        "&error=" + Uri.EscapeDataString(message);

    if (string.IsNullOrWhiteSpace(newPassword))
        return Results.Redirect(RedirectBackWithError("New password is required."));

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
        return Results.Redirect(RedirectBackWithError(ex.Message));
    }

    var newPasswordHash = Convert.ToBase64String(
        System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(newPassword)));

    var loginCtx = await mediator.Send(
        new GetLoginContextQuery(email, newPasswordHash, tenantId),
        ctx.RequestAborted);

    if (loginCtx is null)
    {
        return Results.Redirect("/account/login?error=" +
            Uri.EscapeDataString("Invalid email or password."));
    }

    var claims = BuildLoginClaims(loginCtx, tenantId, tenantForResolve.Slug);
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

app.MapPost("/account/request-access", async (HttpContext ctx, IMediator mediator) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var fullName = form["fullName"].ToString().Trim();
    var email = form["email"].ToString().Trim();
    var companyName = form["companyName"].ToString().Trim();
    var message = form["message"].ToString();

    if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(companyName))
        return Results.Ok(new { success = false, message = "Please fill in all required fields." });

    await mediator.Send(new SubmitAccessRequestCommand(fullName, email, companyName,
        string.IsNullOrWhiteSpace(message) ? null : message), ctx.RequestAborted);

    // Admin notification — confirmed in scope (Q6). Best-effort: a failed
    // notification email must never block the submission itself succeeding.
    try
    {
        var dispatcher = ctx.RequestServices.GetRequiredService<IESEnterprise.CampaignManagement.Application.Services.IEmailDispatcher>();
        var adminEmail = ctx.RequestServices.GetRequiredService<IConfiguration>()["Tenancy:AccessRequestNotifyEmail"];
        if (!string.IsNullOrWhiteSpace(adminEmail))
        {
            await dispatcher.SendDirectAsync(
                adminEmail,
                "New ClarionSphere access request",
                $"<p><strong>{System.Net.WebUtility.HtmlEncode(fullName)}</strong> ({System.Net.WebUtility.HtmlEncode(email)}) " +
                $"from <strong>{System.Net.WebUtility.HtmlEncode(companyName)}</strong> has requested access.</p>" +
                $"<p>{System.Net.WebUtility.HtmlEncode(message ?? "(no message)")}</p>" +
                "<p>Review in OpsPortal → Access Requests.</p>",
                Guid.Empty, // no tenant — this is a platform-level notification
                ctx.RequestAborted);
        }
    }
    catch (Exception ex)
    {
        ctx.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("RequestAccess").LogWarning(ex, "Access-request admin notification email failed to send.");
    }

    return Results.Ok(new { success = true, message = "Thanks — we'll be in touch." });
})
.RequireRateLimiting("WorkspaceLookup") // reused — same anonymous-abuse posture, no need for a new policy
.AllowAnonymous()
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
    // (see /account/login/sso-redirect) survives the round-trip in Properties.Items.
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
        // not a credential-guessing attempt to obscure. Also confirmed this
        // session: SSO does NOT auto-create a user. The account must already
        // exist in our system for this tenant, or this branch fires.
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

// ── POST /account/forgot-password/check — reuses the SAME picker logic as
// login. Rate-limited identically to /account/login/check. ──────────────
app.MapPost("/account/forgot-password/check", async (HttpContext ctx, LoginCheckRequest req, IMediator mediator) =>
{
    var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
    if (string.IsNullOrWhiteSpace(email))
        return Results.Ok(new LoginCheckResponse("error", Message: "Email is required."));

    var workspaces = await mediator.Send(new FindWorkspacesForEmailQuery(email), ctx.RequestAborted);
    if (!string.IsNullOrWhiteSpace(req.TenantSlug))
        workspaces = workspaces.Where(w => w.TenantSlug == req.TenantSlug).ToList();

    // Q5 confirmed: picker for multi-tenant, same as login.
    if (workspaces.Count > 1)
    {
        var list = workspaces.Select(w => new WorkspaceOption(w.TenantSlug, w.CompanyName)).ToList();
        return Results.Ok(new LoginCheckResponse("picker", Email: email, Workspaces: list));
    }

    // Q4 confirmed: single match OR zero matches both resolve to the SAME
    // neutral "ready to send" outcome here — no disclosure either way. The
    // actual send (or silent no-op) happens in /request below.
    var tenantSlug = workspaces.Count == 1 ? workspaces[0].TenantSlug : null;
    return Results.Ok(new LoginCheckResponse("password" /* reused as "ready" signal */,
        Email: email, TenantName: tenantSlug));
})
.RequireRateLimiting("WorkspaceLookup")
.AllowAnonymous()
.DisableAntiforgery();

// ── POST /account/forgot-password/request — ALWAYS returns the same message ──
app.MapPost("/account/forgot-password/request", async (HttpContext ctx, IMediator mediator) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var tenantSlug = form["tenantSlug"].ToString();

    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var tenant = await tenantStore.FindBySlugAsync(tenantSlug, ctx.RequestAborted);

    if (tenant is not null)
    {
        var tenantContext = ctx.RequestServices.GetRequiredService<TenantContext>();
        tenantContext.Resolve(
            new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenant.TenantId.Value),
            tenant.Slug);

        var result = await mediator.Send(
            new RequestPasswordResetCommand(email, tenant.TenantId.Value), ctx.RequestAborted);

        if (result.EmailSent && result.RawTokenForEmail is not null)
        {
            var configuredBaseUrl = ctx.RequestServices.GetRequiredService<IConfiguration>()["Tenancy:PublicBaseUrl"];
            var baseUrl = string.IsNullOrWhiteSpace(configuredBaseUrl)
                ? $"{ctx.Request.Scheme}://{ctx.Request.Host}" // fallback: same-machine dev only
                : configuredBaseUrl.TrimEnd('/');

            var resetUrl = $"{baseUrl}/account/reset-password" +
                            $"?token={Uri.EscapeDataString(result.RawTokenForEmail)}&tenantId={tenant.TenantId.Value}";

            var dispatcher = ctx.RequestServices.GetRequiredService<IESEnterprise.CampaignManagement.Application.Services.IEmailDispatcher>();

            // Composition-root-level orchestration — Program.cs resolves
            // IEmailDispatcher directly rather than SecurityAndAccess taking a
            // dependency on CampaignManagement (ADR-004). SendDirectAsync is
            // the lazy-resolved, contact-independent path confirmed safe for
            // this in SmtpEmailDispatcher's own doc comments.
            await dispatcher.SendDirectAsync(
                email,
                "Reset your ClarionSphere password",
                $"<p>Hi {System.Net.WebUtility.HtmlEncode(result.UserFullName)},</p>" +
                $"<p>Click below to reset your password. This link expires in 1 hour.</p>" +
                $"<p><a href=\"{resetUrl}\">Reset your password</a></p>" +
                $"<p>If you didn't request this, you can safely ignore this email.</p>",
                tenant.TenantId.Value,
                ctx.RequestAborted);
        }
        // result.EmailSent == false (user doesn't exist/inactive) → silently
        // do nothing. Same response either way, per Q4.
    }

    // ALWAYS the same neutral response — tenant not found, user not found,
    // and success all look identical from here.
    return Results.Ok(new { message = "If that email is registered, we've sent a password reset link." });
})
.RequireRateLimiting("WorkspaceLookup")
.AllowAnonymous()
.DisableAntiforgery();

// ── GET /account/reset-password — new-password form ──────────────────────
app.MapGet("/account/reset-password", (HttpContext ctx) =>
{
    var token = ctx.Request.Query["token"].ToString();
    var tenantId = ctx.Request.Query["tenantId"].ToString();
    return Results.Content(BuildResetPasswordHtml(token, tenantId, string.Empty), "text/html");
});

// ── POST /account/reset-password — Q6 confirmed: back to login, no auto-signin ──
app.MapPost("/account/reset-password", async (HttpContext ctx, IMediator mediator) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var token = form["token"].ToString();
    var tenantIdRaw = form["tenantId"].ToString();
    var newPassword = form["newPassword"].ToString();
    var confirmPassword = form["confirmPassword"].ToString();

    if (!Guid.TryParse(tenantIdRaw, out var tenantId))
        return Results.Redirect("/account/login?error=" + Uri.EscapeDataString("Session expired. Please try again."));

    var tenantStore = ctx.RequestServices.GetRequiredService<ITenantStore>();
    var tenantForResolve = await tenantStore.FindByIdAsync(
        new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId), ctx.RequestAborted);
    if (tenantForResolve is null)
        return Results.Redirect("/account/login?error=" + Uri.EscapeDataString("Invalid reset link."));

    var tenantContext = ctx.RequestServices.GetRequiredService<TenantContext>();
    tenantContext.Resolve(
        new IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId(tenantId),
        tenantForResolve.Slug);

    if (string.IsNullOrWhiteSpace(newPassword) || newPassword != confirmPassword)
        return Results.Content(
            BuildResetPasswordHtml(token, tenantIdRaw, "Passwords do not match or are empty."),
            "text/html");

    var success = await mediator.Send(new ResetPasswordCommand(token, tenantId, newPassword), ctx.RequestAborted);

    if (!success)
        return Results.Content(
            BuildResetPasswordHtml(token, tenantIdRaw, "This reset link is invalid or has expired. Please request a new one."),
            "text/html");

    // Q6 confirmed: NOT auto-login — back to the normal login screen.
    return Results.Redirect("/account/login?message=" +
        Uri.EscapeDataString("Your password has been reset. Please sign in."));
})
.DisableAntiforgery();


// ═══════════════════════════════════════════════════════════════════════════
// LOCAL FUNCTIONS
// These MUST all appear here, immediately after the top-level statements and
// BEFORE any type declaration (record/class) below — C# (CS8803) requires
// every top-level statement/local-function region to be contiguous, with
// namespace/type declarations only allowed after all of it. Do not move any
// `record`/`class` declaration above this block again.
// ═══════════════════════════════════════════════════════════════════════════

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
        new("permissions", string.Join(",", loginCtx.Permissions)),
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

    var permClaim = cp.FindFirst("permissions");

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

    identity.AddClaim(Dest("permissions", Val("permissions"),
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

// ── BuildAuthShellHtml — shared split-screen page frame ────────────────────
// Every auth-flow page (login, forced password change, read-only notice)
// renders inside the same left brand panel + right form-panel card + footer
// shell, so they visually match. Previously the login page had its own
// full split-screen markup while the other two still used the old
// single-banner layout (LoginBanner) with no CSS backing it anymore — that
// was a real regression (unstyled banner, an uncentered .card sitting flush
// left) fixed by routing all three through this one shell.
// ── BuildAuthShellHtml — footer now points to the real marketing domain ───
static string BuildAuthShellHtml(string pageTitle, string cardInnerHtml, string extraBodyHtml = "")
{
    var css = LoginCss.Value;
    var brandPanel = BrandPanel.Html;
    return "<!DOCTYPE html><html lang=\"en\"><head>" +
           "<meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>" +
           $"<title>{System.Net.WebUtility.HtmlEncode(pageTitle)}</title>" +
           $"<style>{css}</style></head><body>" +
           "<div class=\"split-container\">" +
           brandPanel +
           "<div class=\"form-panel\"><div class=\"card\">" +
           cardInnerHtml +
           "</div></div>" +
           "</div>" +
           "<footer class=\"page-footer\">" +
           "<span>© 2025 ClarionSphere. All rights reserved.</span>" +
           "<span class=\"footer-sep\"></span>" +
           // CONFIRM: exact paths for /legal/terms and support — using best-guess
           // structure matching the confirmed privacy URL until told otherwise.
           "<a href=\"https://www.clarionsphere.com/legal/privacy\" target=\"_blank\" rel=\"noopener\">Privacy Policy</a>" +
           "<span class=\"footer-sep\"></span>" +
           "<a href=\"https://www.clarionsphere.com/legal/terms\" target=\"_blank\" rel=\"noopener\">Terms of Service</a>" +
           "<span class=\"footer-sep\"></span>" +
           "<a href=\"https://www.clarionsphere.com/support\" target=\"_blank\" rel=\"noopener\">Support</a>" +
           "</footer>" +
           extraBodyHtml +
           "</body></html>";
}

static string BuildForgotPasswordHtml()
{
    var cardInner =
        "<h1 class=\"card-heading\">Forgot password?</h1>" +
        "<div class=\"subtitle\">Enter your work email and we'll send you a reset link.</div>" +
        "<div class=\"error\" id=\"error\" style=\"display:none\"></div>" +
        "<div class=\"info\" id=\"info\" style=\"display:none\"></div>" +
        "<form id=\"forgotForm\">" +
        "<div id=\"emailSection\">" +
        "<label for=\"email\">Email address</label>" +
        "<div class=\"input-wrapper\">" +
        "<span class=\"input-icon\"><svg width=\"18\" height=\"18\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#6b7280\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><rect x=\"2\" y=\"4\" width=\"20\" height=\"16\" rx=\"2\"/><polyline points=\"2,4 12,13 22,4\"/></svg></span>" +
        "<input id=\"email\" name=\"email\" type=\"email\" autocomplete=\"email\" required autofocus placeholder=\"Enter your work email\" class=\"has-left-icon\"/>" +
        "</div></div>" +
        "<div id=\"pickerSection\" style=\"display:none\"></div>" +
        "<button type=\"submit\" id=\"submitBtn\" class=\"btn-primary\">Send reset link</button>" +
        "</form>" +
        "<div class=\"request-access\"><a href=\"/account/login\">Back to sign in</a></div>";

    var script = """
        <script>
        (function () {
          const form = document.getElementById('forgotForm');
          const emailInput = document.getElementById('email');
          const pickerSection = document.getElementById('pickerSection');
          const errorDiv = document.getElementById('error');
          const infoDiv = document.getElementById('info');
          const submitBtn = document.getElementById('submitBtn');
          let resolvedTenantSlug = null;

          function showError(msg) { errorDiv.textContent = msg; errorDiv.style.display = 'block'; infoDiv.style.display = 'none'; }
          function showInfo(msg) { infoDiv.textContent = msg; infoDiv.style.display = 'block'; errorDiv.style.display = 'none'; }

          async function sendReset(tenantSlug) {
            const resp = await fetch('/account/forgot-password/request', {
              method: 'POST',
              headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
              body: new URLSearchParams({ email: emailInput.value.trim(), tenantSlug: tenantSlug || '' })
            });
            const data = await resp.json();
            showInfo(data.message);
            form.style.display = 'none';
          }

          async function check(tenantSlug) {
            const resp = await fetch('/account/forgot-password/check', {
              method: 'POST',
              headers: { 'Content-Type': 'application/json' },
              body: JSON.stringify({ email: emailInput.value.trim(), tenantSlug: tenantSlug || null })
            });
            const data = await resp.json();

            if (data.outcome === 'error') { showError(data.message); return; }

            if (data.outcome === 'picker') {
              pickerSection.style.display = 'block';
              pickerSection.innerHTML = '<label>Select your workspace</label>' +
                data.workspaces.map(w =>
                  '<button type="button" class="workspace-option" data-slug="' + w.tenantSlug + '">' +
                  w.companyName + '</button>'
                ).join('');
              pickerSection.querySelectorAll('.workspace-option').forEach(btn => {
                btn.addEventListener('click', () => sendReset(btn.dataset.slug));
              });
              submitBtn.style.display = 'none';
              return;
            }

            // 'password'-shaped response reused here as "ready to send" —
            // includes zero-match case too (Q4: no disclosure either way).
            await sendReset(data.tenantName);
          }

          form.addEventListener('submit', (e) => {
            e.preventDefault();
            check();
          });
        })();
        </script>
        """;

    return BuildAuthShellHtml("ClarionSphere — Forgot Password", cardInner, script);
}

static string BuildResetPasswordHtml(string token, string tenantId, string errorMessage)
{
    var safeToken = System.Net.WebUtility.HtmlEncode(token);
    var safeTenantId = System.Net.WebUtility.HtmlEncode(tenantId);
    var errorHtml = string.IsNullOrEmpty(errorMessage)
        ? string.Empty
        : $"<div class=\"error\">{System.Net.WebUtility.HtmlEncode(errorMessage)}</div>";

    var cardInner =
        "<h1 class=\"card-heading\">Set a new password</h1>" +
        "<div class=\"subtitle\">Choose a new password for your account.</div>" +
        errorHtml +
        "<form method=\"post\" action=\"/account/reset-password\">" +
        $"<input type=\"hidden\" name=\"token\" value=\"{safeToken}\"/>" +
        $"<input type=\"hidden\" name=\"tenantId\" value=\"{safeTenantId}\"/>" +
        "<label for=\"newPassword\">New password</label>" +
        "<div class=\"input-wrapper\"><input id=\"newPassword\" name=\"newPassword\" type=\"password\" required autofocus placeholder=\"Enter a new password\"/></div>" +
        "<label for=\"confirmPassword\">Confirm new password</label>" +
        "<div class=\"input-wrapper\"><input id=\"confirmPassword\" name=\"confirmPassword\" type=\"password\" required placeholder=\"Re-enter the new password\"/></div>" +
        "<button type=\"submit\" class=\"btn-primary\">Set new password</button>" +
        "</form>";

    return BuildAuthShellHtml("ClarionSphere — Reset Password", cardInner);
}

app.MapGet("/account/forgot-password", () => Results.Content(BuildForgotPasswordHtml(), "text/html"));

static string BuildRequestAccessHtml()
{
    var cardInner =
        "<h1 class=\"card-heading\">Request access</h1>" +
        "<div class=\"subtitle\">Tell us about your organization and we'll be in touch.</div>" +
        "<div class=\"error\" id=\"error\" style=\"display:none\"></div>" +
        "<div class=\"info\" id=\"info\" style=\"display:none\"></div>" +
        "<form id=\"requestForm\">" +
        "<div id=\"formFields\">" +
        "<label for=\"fullName\">Full name</label>" +
        "<div class=\"input-wrapper\"><input id=\"fullName\" name=\"fullName\" type=\"text\" required autofocus placeholder=\"Your full name\"/></div>" +
        "<label for=\"email\">Work email</label>" +
        "<div class=\"input-wrapper\"><input id=\"email\" name=\"email\" type=\"email\" required placeholder=\"you@company.com\"/></div>" +
        "<label for=\"companyName\">Company name</label>" +
        "<div class=\"input-wrapper\"><input id=\"companyName\" name=\"companyName\" type=\"text\" required placeholder=\"Your company\"/></div>" +
        "<label for=\"message\">Message (optional)</label>" +
        "<div class=\"input-wrapper\"><input id=\"message\" name=\"message\" type=\"text\" placeholder=\"Tell us a bit about your needs\"/></div>" +
        "</div>" +
        "<button type=\"submit\" id=\"submitBtn\" class=\"btn-primary\">Request access</button>" +
        "</form>" +
        "<div class=\"request-access\"><a href=\"/account/login\">Back to sign in</a></div>";

    var script = """
        <script>
        (function () {
          const form = document.getElementById('requestForm');
          const formFields = document.getElementById('formFields');
          const submitBtn = document.getElementById('submitBtn');
          const errorDiv = document.getElementById('error');
          const infoDiv = document.getElementById('info');

          form.addEventListener('submit', async (e) => {
            e.preventDefault();
            const resp = await fetch('/account/request-access', {
              method: 'POST',
              headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
              body: new URLSearchParams({
                fullName: document.getElementById('fullName').value.trim(),
                email: document.getElementById('email').value.trim(),
                companyName: document.getElementById('companyName').value.trim(),
                message: document.getElementById('message').value.trim()
              })
            });
            const data = await resp.json();

            if (data.success) {
              infoDiv.textContent = data.message;
              infoDiv.style.display = 'block';
              errorDiv.style.display = 'none';
              formFields.style.display = 'none';
              submitBtn.style.display = 'none';
            } else {
              errorDiv.textContent = data.message;
              errorDiv.style.display = 'block';
            }
          });
        })();
        </script>
        """;

    return BuildAuthShellHtml("ClarionSphere — Request Access", cardInner, script);
}

app.MapGet("/account/request-access", () => Results.Content(BuildRequestAccessHtml(), "text/html"));


app.Run();

// ── BuildLoginPageHtml — SSO hidden until resolved, Forgot Password hidden
// pending its own session, Request Access removed entirely ────────────────
static string BuildLoginPageHtml(string returnUrl)
{
    var safeReturnUrl = System.Net.WebUtility.HtmlEncode(returnUrl);
    var cardInner =
        "<div class=\"lang-selector-row\">" +
        "<button type=\"button\" class=\"lang-btn\">" +
        "<svg width=\"16\" height=\"16\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#9ca3af\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><circle cx=\"12\" cy=\"12\" r=\"10\"/><line x1=\"2\" y1=\"12\" x2=\"22\" y2=\"12\"/><path d=\"M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z\"/></svg>" +
        "<span>English (US)</span>" +
        "<svg width=\"14\" height=\"14\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#9ca3af\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><polyline points=\"6 9 12 15 18 9\"/></svg>" +
        "</button></div>" +
        "<h1 class=\"card-heading\">Welcome back</h1>" +
        "<div class=\"subtitle\">Sign in to access your ClarionSphere account</div>" +
        "<div class=\"error\" id=\"error\" style=\"display:none\"></div>" +
        "<form id=\"loginForm\" method=\"post\" action=\"/account/login/password\">" +
        $"<input type=\"hidden\" name=\"returnUrl\" value=\"{safeReturnUrl}\"/>" +
        "<input type=\"hidden\" id=\"tenantId\" name=\"tenantId\" value=\"\"/>" +
        "<div id=\"emailSection\">" +
        "<label for=\"email\">Email address</label>" +
        "<div class=\"input-wrapper\">" +
        "<span class=\"input-icon\"><svg width=\"18\" height=\"18\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#6b7280\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><rect x=\"2\" y=\"4\" width=\"20\" height=\"16\" rx=\"2\"/><polyline points=\"2,4 12,13 22,4\"/></svg></span>" +
        "<input id=\"email\" name=\"email\" type=\"email\" autocomplete=\"email\" required autofocus placeholder=\"Enter your work email\" class=\"has-left-icon\"/>" +
        "</div></div>" +
        "<div id=\"passwordSection\" style=\"display:none\">" +
        "<label for=\"password\">Password</label>" +
        "<div class=\"input-wrapper\">" +
        "<span class=\"input-icon\"><svg width=\"18\" height=\"18\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#6b7280\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><rect x=\"3\" y=\"11\" width=\"18\" height=\"11\" rx=\"2\" ry=\"2\"/><path d=\"M7 11V7a5 5 0 0 1 10 0v4\"/></svg></span>" +
        "<input id=\"password\" name=\"password\" type=\"password\" autocomplete=\"current-password\" placeholder=\"Enter your password\" class=\"has-left-icon has-right-icon\"/>" +
        "<button type=\"button\" id=\"togglePassword\" class=\"input-icon-right\">" +
        "<svg width=\"18\" height=\"18\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#6b7280\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z\"/><circle cx=\"12\" cy=\"12\" r=\"3\"/></svg>" +
        "</button></div>" +
        "<div class=\"checkbox-forgot-row\">" +
        "<label class=\"checkbox-row\"><input type=\"checkbox\" name=\"rememberMe\"/> Remember me</label>" +
        "<a href=\"/account/forgot-password\" class=\"forgot-link\">Forgot password?</a>" +
        "</div></div>" +
        "<div id=\"pickerSection\" style=\"display:none\"></div>" +
        "<button type=\"submit\" id=\"submitBtn\" class=\"btn-primary\">Continue</button>" +
        // OR divider + SSO button — both start HIDDEN. Only revealed once
        // check() resolves a tenant that has SSO configured. Clicking the
        // button (once revealed) navigates to the stored redirect URL — it
        // does NOT re-trigger check(), since the tenant is already resolved
        // at that point.
        "<div class=\"or-divider\" id=\"ssoDivider\" style=\"display:none\"><span>OR</span></div>" +
        "<button type=\"button\" id=\"ssoButton\" class=\"btn-sso\" style=\"display:none\">" +
        "<svg width=\"18\" height=\"18\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#9ca3af\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z\"/></svg>" +
        " Sign in with SSO</button>" +
        "</form>" +
        "<div class=\"request-access\">New to ClarionSphere? <a href=\"/account/request-access\">Request access</a></div>";
    // Request Access block REMOVED entirely, per this round's instruction.

    var script = """
        <script>
        (function () {
          const form = document.getElementById('loginForm');
          const emailInput = document.getElementById('email');
          const passwordSection = document.getElementById('passwordSection');
          const passwordInput = document.getElementById('password');
          const pickerSection = document.getElementById('pickerSection');
          const errorDiv = document.getElementById('error');
          const tenantIdInput = document.getElementById('tenantId');
          const submitBtn = document.getElementById('submitBtn');
          const togglePasswordBtn = document.getElementById('togglePassword');
          const ssoButton = document.getElementById('ssoButton');
          const ssoDivider = document.getElementById('ssoDivider');
          let resolvedMode = null;
          let ssoRedirectUrl = null;

          if (togglePasswordBtn) {
            togglePasswordBtn.addEventListener('click', function () {
              const type = passwordInput.getAttribute('type') === 'password' ? 'text' : 'password';
              passwordInput.setAttribute('type', type);
            });
          }

          function showError(msg) {
            errorDiv.textContent = msg;
            errorDiv.style.display = 'block';
          }
          function clearError() { errorDiv.style.display = 'none'; }

          function resetSso() {
            ssoRedirectUrl = null;
            ssoButton.style.display = 'none';
            ssoDivider.style.display = 'none';
          }

          async function check(tenantSlug) {
            clearError();
            const resp = await fetch('/account/login/check', {
              method: 'POST',
              headers: { 'Content-Type': 'application/json' },
              body: JSON.stringify({
                email: emailInput.value.trim(),
                tenantSlug: tenantSlug || null,
                returnUrl: form.returnUrl.value
              })
            });
            const data = await resp.json();

            if (data.outcome === 'error') {
              showError(data.message);
              resolvedMode = null;
              passwordSection.style.display = 'none';
              pickerSection.style.display = 'none';
              resetSso();
              return;
            }

            if (data.outcome === 'sso') {
              // CHANGED THIS ROUND: no longer auto-redirects. Reveals the
              // SSO button/divider instead; actual navigation happens on
              // click, via ssoButton's own listener below.
              resolvedMode = 'sso';
              passwordSection.style.display = 'none';
              pickerSection.style.display = 'none';
              ssoRedirectUrl = data.redirectUrl;
              ssoButton.style.display = 'flex';
              ssoDivider.style.display = 'flex';
              submitBtn.style.display = 'none';
              return;
            }

            if (data.outcome === 'picker') {
              resolvedMode = 'picker';
              passwordSection.style.display = 'none';
              pickerSection.style.display = 'block';
              resetSso();
              pickerSection.innerHTML = '<label>Select your workspace</label>' +
                data.workspaces.map(w =>
                  '<button type="button" class="workspace-option" data-slug="' + w.tenantSlug + '">' +
                  w.companyName + '</button>'
                ).join('');
              pickerSection.querySelectorAll('.workspace-option').forEach(btn => {
                btn.addEventListener('click', () => check(btn.dataset.slug));
              });
              return;
            }

            if (data.outcome === 'password') {
              resolvedMode = 'password';
              tenantIdInput.value = data.tenantId;
              pickerSection.style.display = 'none';
              passwordSection.style.display = 'block';
              submitBtn.style.display = 'flex';
              resetSso(); // this tenant has no SSO — confirmed, button stays hidden
              passwordInput.focus();
            }
          }

          emailInput.addEventListener('blur', () => {
            if (emailInput.value.trim() && resolvedMode !== 'password' && resolvedMode !== 'sso') check();
          });

          form.addEventListener('submit', (e) => {
            if (resolvedMode !== 'password') {
              e.preventDefault();
              check();
            }
          });

          ssoButton.addEventListener('click', () => {
            if (ssoRedirectUrl) window.location.href = ssoRedirectUrl;
          });
        })();
        </script>
        """;
    return BuildAuthShellHtml("ClarionSphere — Sign In", cardInner, script);
}

// ── BuildChangePasswordStepHtml — forced password change ──────────────────
// Rebuilt onto BuildAuthShellHtml this session — previously used the old
// LoginBanner + bare .card, which had no styling left once LoginCss was
// replaced (see the shell's own doc comment for the regression this fixed).
static string BuildChangePasswordStepHtml(string errorHtml, string email, Guid tenantId, string returnUrl)
{
    var lockIcon =
        "<svg width=\"18\" height=\"18\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#6b7280\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><rect x=\"3\" y=\"11\" width=\"18\" height=\"11\" rx=\"2\" ry=\"2\"/><path d=\"M7 11V7a5 5 0 0 1 10 0v4\"/></svg>";

    var cardInner =
        "<h1 class=\"card-heading\">Set a new password</h1>" +
        $"<div class=\"subtitle\">For security, {System.Net.WebUtility.HtmlEncode(email)} must set a new password before continuing.</div>" +
        errorHtml +
        "<form method=\"post\" action=\"/account/login/change-password\">" +
        $"<input type=\"hidden\" name=\"email\" value=\"{System.Net.WebUtility.HtmlEncode(email)}\"/>" +
        $"<input type=\"hidden\" name=\"tenantId\" value=\"{tenantId}\"/>" +
        $"<input type=\"hidden\" name=\"returnUrl\" value=\"{System.Net.WebUtility.HtmlEncode(returnUrl)}\"/>" +
        "<label for=\"currentPassword\">Current password</label>" +
        "<div class=\"input-wrapper\">" +
        $"<span class=\"input-icon\">{lockIcon}</span>" +
        "<input id=\"currentPassword\" name=\"currentPassword\" type=\"password\" autocomplete=\"current-password\" required autofocus placeholder=\"Enter your current password\" class=\"has-left-icon\"/>" +
        "</div>" +
        "<label for=\"newPassword\">New password</label>" +
        "<div class=\"input-wrapper\">" +
        $"<span class=\"input-icon\">{lockIcon}</span>" +
        "<input id=\"newPassword\" name=\"newPassword\" type=\"password\" autocomplete=\"new-password\" required placeholder=\"Enter a new password\" class=\"has-left-icon\"/>" +
        "</div>" +
        "<label for=\"confirmPassword\">Confirm new password</label>" +
        "<div class=\"input-wrapper\">" +
        $"<span class=\"input-icon\">{lockIcon}</span>" +
        "<input id=\"confirmPassword\" name=\"confirmPassword\" type=\"password\" autocomplete=\"new-password\" required placeholder=\"Re-enter the new password\" class=\"has-left-icon\"/>" +
        "</div>" +
        "<button type=\"submit\" class=\"btn-primary\">Set new password</button>" +
        "</form>";

    return BuildAuthShellHtml("ClarionSphere — Change Your Password", cardInner);
}

// ── Readonly tenant notice, shown AFTER sign-in ──
// NOT a form, NOT a gate — the user is already authenticated by the time
// this renders. This is purely informational: "you're in, but writes are
// disabled tenant-wide right now."
// Does NOT handle Suspended tenants — see the doc comment at the call site.
// Rebuilt onto BuildAuthShellHtml this session — see BuildChangePasswordStepHtml's
// comment for why (same regression, same fix).
static string BuildReadOnlyNoticeHtml(string returnUrl, string companyName)
{
    var safeReturnUrl = System.Net.WebUtility.HtmlEncode(returnUrl);
    var safeCompanyName = System.Net.WebUtility.HtmlEncode(companyName);

    var cardInner =
        "<h1 class=\"card-heading\">Read-only workspace</h1>" +
        $"<div class=\"subtitle\"><strong>{safeCompanyName}</strong> is currently in read-only mode. " +
        "You can sign in and view data as usual, but changes can't be saved until read-only mode is lifted.</div>" +
        $"<a class=\"btn-primary\" style=\"text-decoration:none\" href=\"{safeReturnUrl}\">Continue to ClarionSphere →</a>";

    return BuildAuthShellHtml("ClarionSphere — Read-Only Workspace", cardInner);
}

// ═══════════════════════════════════════════════════════════════════════════
// TYPE DECLARATIONS
// Everything below this point is a record/class declaration. Nothing that
// looks like a bare top-level statement or local function may appear below
// this line — if you add one, move it up into the LOCAL FUNCTIONS block above.
// ═══════════════════════════════════════════════════════════════════════════

// ── DTOs for the combined check endpoint ──────────────────────────────────
public sealed record LoginCheckRequest(string Email, string? TenantSlug, string? ReturnUrl);

public sealed record LoginCheckResponse(
    string Outcome,                              // "password" | "sso" | "picker" | "error"
    string? Email = null,
    Guid? TenantId = null,
    string? TenantName = null,
    string? RedirectUrl = null,
    List<WorkspaceOption>? Workspaces = null,
    string? Message = null);

public sealed record WorkspaceOption(string TenantSlug, string CompanyName);

// ── LoginCss — split-screen ClarionSphere layout ──────────────────────────
// Replaces the earlier single-card CSS entirely. Every auth page
// (BuildLoginPageHtml, BuildChangePasswordStepHtml, BuildReadOnlyNoticeHtml)
// now renders through BuildAuthShellHtml, so this is the ONLY stylesheet in
// play across all three — there is no more per-page CSS drift possible.
file static class LoginCss
{
    public static readonly string Value = $$"""
        @import url('https://fonts.googleapis.com/css2?family=Inter:wght@300;400;500;600;700;800&family=Rajdhani:wght@600;700&display=swap');

        *, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }

        body {
            font-family: 'Inter', system-ui, sans-serif;
            background: #0e0b1f;
            color: #e5e7eb;
            min-height: 100vh;
            display: flex;
            flex-direction: column;
        }

        /* ── Split layout ─────────────────────────────────────────────────── */
        .split-container {
            display: flex;
            flex: 1;
            min-height: calc(100vh - 52px);
        }

        @media (max-width: 900px) {
            .split-container { flex-direction: column; }
        }

        /* ── Left panel — brand side ──────────────────────────────────────── */
        .brand-panel {
            flex: 1 1 50%;
            background: #0e0b1f;
            display: flex;
            flex-direction: column;
            justify-content: center;
            padding: 52px 52px 48px;
            position: relative;
            overflow: hidden;
        }

        /* Warm purple bottom-left glow */
        .brand-panel::before {
            content: '';
            position: absolute;
            bottom: 0; left: 0;
            width: 70%; height: 55%;
            background: radial-gradient(ellipse at 20% 90%, rgba(139,92,246,0.35) 0%, rgba(109,40,217,0.15) 40%, transparent 70%);
            pointer-events: none;
        }

        /* Magenta accent glow */
        .brand-panel::after {
            content: '';
            position: absolute;
            bottom: 10%; left: 35%;
            width: 50%; height: 35%;
            background: radial-gradient(ellipse at center, rgba(192,38,211,0.2) 0%, transparent 70%);
            pointer-events: none;
        }

        .brand-logo-block {
            display: flex;
            flex-direction: column;
            align-items: center;
            margin-bottom: 8px;
            position: relative;
            z-index: 1;
        }

        .brand-logo-block img {
            width: 560px;
            max-width: 100%;
            mix-blend-mode: lighten;
        }

        .brand-tagline-block {
            position: relative;
            z-index: 1;
            margin-bottom: 48px;
            padding-left: 16px;
            border-left: 3px solid #7c3aed;
        }

        .brand-tagline-block h1 {
            font-size: 26px;
            font-weight: 800;
            line-height: 1.25;
            letter-spacing: -0.01em;
            color: #ffffff;
        }

        .feature-list {
            display: flex;
            flex-direction: column;
            gap: 20px;
            position: relative;
            z-index: 1;
        }

        .feature-item {
            display: flex;
            gap: 16px;
            align-items: flex-start;
        }

        .feature-icon {
            flex: 0 0 auto;
            width: 48px;
            height: 48px;
            border-radius: 12px;
            display: flex;
            align-items: center;
            justify-content: center;
            font-size: 20px;
        }

        .feature-icon.purple { background: rgba(109,40,217,0.35); }
        .feature-icon.indigo { background: rgba(79,70,229,0.35); }
        .feature-icon.blue   { background: rgba(37,99,235,0.30); }

        .feature-text h3 {
            font-size: 15px;
            font-weight: 700;
            margin-bottom: 3px;
            color: #ffffff;
        }

        .feature-text p {
            font-size: 13px;
            color: #94a3b8;
            line-height: 1.5;
        }

        /* ── Right panel — form side ──────────────────────────────────────── */
        .form-panel {
            flex: 1 1 50%;
            background: #0e0b1f;
            display: flex;
            align-items: center;
            justify-content: center;
            padding: 40px 32px;
        }

        .card {
            background: #111827;
            border: 1px solid rgba(255,255,255,0.08);
            border-radius: 16px;
            box-shadow: 0 24px 64px rgba(0,0,0,0.5), 0 4px 16px rgba(0,0,0,0.3);
            padding: 36px 40px 40px;
            width: 100%;
            max-width: 480px;
        }

        /* Language selector */
        .lang-selector-row {
            display: flex;
            justify-content: flex-end;
            margin-bottom: 28px;
        }

        .lang-btn {
            display: flex;
            align-items: center;
            gap: 6px;
            background: rgba(255,255,255,0.05);
            border: 1px solid rgba(255,255,255,0.09);
            border-radius: 8px;
            padding: 6px 12px;
            color: #9ca3af;
            font-size: 13px;
            font-family: inherit;
            cursor: pointer;
        }

        .card-heading {
            font-size: 28px;
            font-weight: 800;
            color: #ffffff;
            letter-spacing: -0.02em;
            margin-bottom: 6px;
        }

        .subtitle {
            font-size: 14px;
            color: #6b7280;
            margin-bottom: 24px;
            line-height: 1.5;
        }

        /* ── Form labels ──────────────────────────────────────────────────── */
        label {
            display: block;
            font-size: 13px;
            font-weight: 600;
            color: #d1d5db;
            margin-bottom: 8px;
        }

        /* ── Input wrappers with icons ────────────────────────────────────── */
        .input-wrapper {
            position: relative;
            margin-bottom: 16px;
        }

        .input-icon {
            position: absolute;
            left: 14px;
            top: 50%;
            transform: translateY(-50%);
            pointer-events: none;
            display: flex;
            align-items: center;
        }

        .input-icon-right {
            position: absolute;
            right: 14px;
            top: 50%;
            transform: translateY(-50%);
            background: none;
            border: none;
            cursor: pointer;
            padding: 0;
            display: flex;
            align-items: center;
        }

        input[type="email"],
        input[type="password"],
        input[type="text"] {
            display: block;
            width: 100%;
            background: #1e2a45;
            border: 1px solid rgba(255,255,255,0.09);
            border-radius: 10px;
            padding: 12px 16px;
            font-size: 14px;
            font-family: inherit;
            color: #e5e7eb;
            outline: none;
            transition: border-color 0.2s;
        }

        input.has-left-icon  { padding-left: 44px; }
        input.has-right-icon { padding-right: 44px; }

        input:focus {
            border-color: rgba(124,58,237,0.6);
        }

        input::placeholder { color: #4b5563; }

        /* ── Remember me + forgot password row ───────────────────────────── */
        .checkbox-forgot-row {
            display: flex;
            align-items: center;
            justify-content: space-between;
            margin-bottom: 20px;
            margin-top: 4px;
        }

        .checkbox-row {
            display: flex;
            align-items: center;
            gap: 8px;
            font-size: 13px;
            font-weight: 400;
            color: #9ca3af;
            margin-bottom: 0;
            cursor: pointer;
        }

        .checkbox-row input[type="checkbox"] {
            width: 16px;
            height: 16px;
            accent-color: #7c3aed;
            cursor: pointer;
            margin-bottom: 0;
        }

        .forgot-link {
            font-size: 13px;
            color: #7c3aed;
            font-weight: 500;
            text-decoration: none;
        }

        .forgot-link:hover { color: #a78bfa; }

        /* ── Primary submit button ────────────────────────────────────────── */
        .btn-primary {
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 8px;
            width: 100%;
            background: linear-gradient(135deg, #6d28d9 0%, #7c3aed 40%, #a21caf 80%, #c026d3 100%);
            color: #ffffff;
            border: none;
            border-radius: 10px;
            padding: 14px 24px;
            font-size: 15px;
            font-weight: 700;
            font-family: inherit;
            cursor: pointer;
            letter-spacing: 0.01em;
            box-shadow: 0 4px 20px rgba(109,40,217,0.4);
            margin-bottom: 20px;
            transition: opacity 0.15s;
        }

        .btn-primary:hover { opacity: 0.9; }

        /* ── OR divider ───────────────────────────────────────────────────── */
        .or-divider {
            display: flex;
            align-items: center;
            gap: 12px;
            margin-bottom: 20px;
        }

        .or-divider::before,
        .or-divider::after {
            content: '';
            flex: 1;
            height: 1px;
            background: rgba(255,255,255,0.08);
        }

        .or-divider span {
            font-size: 12px;
            color: #4b5563;
            font-weight: 500;
            letter-spacing: 0.05em;
        }

        /* ── SSO button ───────────────────────────────────────────────────── */
        .btn-sso {
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 8px;
            width: 100%;
            background: transparent;
            border: 1px solid rgba(255,255,255,0.12);
            border-radius: 10px;
            padding: 13px 24px;
            color: #d1d5db;
            font-size: 15px;
            font-weight: 600;
            font-family: inherit;
            cursor: pointer;
            margin-bottom: 24px;
            transition: background 0.15s, border-color 0.15s;
        }

        .btn-sso:hover {
            background: rgba(255,255,255,0.04);
            border-color: rgba(255,255,255,0.2);
        }

        /* ── Workspace picker ─────────────────────────────────────────────── */
        .workspace-option {
            display: block;
            width: 100%;
            background: #1e2a45;
            border: 1px solid rgba(255,255,255,0.09);
            border-radius: 10px;
            padding: 12px 16px;
            font-size: 14px;
            font-family: inherit;
            color: #e5e7eb;
            margin-bottom: 10px;
            text-align: left;
            cursor: pointer;
            transition: border-color 0.15s;
        }

        .workspace-option:hover { border-color: rgba(124,58,237,0.6); }

        /* ── Request access ───────────────────────────────────────────────── */
        .request-access {
            text-align: center;
            font-size: 13px;
            color: #6b7280;
        }

        .request-access a {
            color: #7c3aed;
            font-weight: 500;
            text-decoration: none;
        }

        .request-access a:hover { color: #a78bfa; }

        /* ── Error block ──────────────────────────────────────────────────── */
        .error {
            background: rgba(239,68,68,0.1);
            border: 1px solid rgba(239,68,68,0.3);
            border-radius: 8px;
            color: #f87171;
            font-size: 13px;
            padding: 10px 14px;
            margin-bottom: 18px;
            line-height: 1.4;
        }

        /* ── Continue link (readonly notice) ─────────────────────────────── */
        .continue-link {
            display: block;
            margin-top: 20px;
            text-align: center;
            color: #7c3aed;
            font-size: 14px;
            text-decoration: none;
            font-weight: 600;
        }

        .continue-link:hover { color: #a78bfa; }

        /* ── Footer ───────────────────────────────────────────────────────── */
        .page-footer {
            height: 52px;
            background: #0e0b1f;
            border-top: 1px solid rgba(255,255,255,0.05);
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 16px;
            font-size: 12px;
            color: #374151;
            flex-wrap: wrap;
            padding: 0 24px;
        }

        .page-footer a {
            color: #4b5563;
            text-decoration: none;
            transition: color 0.15s;
        }

        .page-footer a:hover { color: #9ca3af; }

        .footer-sep {
            width: 1px;
            height: 12px;
            background: #1f2937;
            display: inline-block;
        }
        """;
}

// ── BrandPanel — left-side split-screen branding block ─────────────────────
// Per-tenant banner resolution is explicitly NOT implemented here — the same
// scope note that applied to the old LoginBanner class still applies.
file static class BrandPanel
{
    public static string Html => $"""
        <div class="brand-panel">
          <div class="brand-logo-block">
            <img src="{BrandTokens.DefaultBannerPath}" alt="ClarionSphere — Clarity Across the Sphere"
                 onerror="this.style.display='none'"/>
          </div>          
          <div class="brand-tagline-block">
            <h1>Enterprise Clarity. Controlled Data.<br/>Confident Decisions.</h1>
          </div>
          <div class="feature-list">
            <div class="feature-item">
              <div class="feature-icon purple">
                <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="#a78bfa" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/><path d="M9 12l2 2 4-4"/></svg>
              </div>
              <div class="feature-text">
                <h3>Secure by Design</h3>
                <p>Role-based access and enterprise-grade security keep your data protected.</p>
              </div>
            </div>
            <div class="feature-item">
              <div class="feature-icon indigo">
                <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="#818cf8" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polygon points="12 2 2 7 12 12 22 7 12 2"/><polyline points="2 17 12 22 22 17"/><polyline points="2 12 12 17 22 12"/></svg>
              </div>
              <div class="feature-text">
                <h3>Built for Scale</h3>
                <p>Multi-entity, multi-business-unit architecture that grows with your organization.</p>
              </div>
            </div>
            <div class="feature-item">
              <div class="feature-icon blue">
                <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="#60a5fa" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><line x1="18" y1="20" x2="18" y2="10"/><line x1="12" y1="20" x2="12" y2="4"/><line x1="6" y1="20" x2="6" y2="14"/></svg>
              </div>
              <div class="feature-text">
                <h3>Actionable Insights</h3>
                <p>Real-time dashboards and reports that drive confident business decisions.</p>
              </div>
            </div>
          </div>
        </div>
        """;
}

// ── TenantQuotaContext ────────────────────────────────────────────────────────
public sealed class TenantQuotaContext
{
    public int? ApiRateLimitPerMinute { get; set; }
}

// ── OpenIddict application seeder ─────────────────────────────────────────────
public sealed class OpenIddictSeeder(
    IServiceProvider serviceProvider,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<OpenIddictSeeder> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        // Read from Env/Config (Compose sets these, falls back to localhost for local dev)
        var webRedirectUri = configuration["OpenIddict:Clients:Web:RedirectUri"] ?? "https://localhost:7111/signin-oidc";
        var webPostLogoutUri = configuration["OpenIddict:Clients:Web:PostLogoutRedirectUri"] ?? "https://localhost:7111/signout-callback-oidc";

        var opsRedirectUri = configuration["OpenIddict:Clients:OpsPortal:RedirectUri"] ?? "https://localhost:7016/signin-oidc";
        var opsPostLogoutUri = configuration["OpenIddict:Clients:OpsPortal:PostLogoutRedirectUri"] ?? "https://localhost:7016/signout-callback-oidc";

        // P0-03: client secrets come from configuration, never from source. In Development a local default is
        // used so a fresh checkout still runs. Outside Development the Web secret is REQUIRED (the Web refuses to
        // start without it too), and the Ops Portal client is only created/rotated when its secret is configured.
        var webSecret = ResolveSecret("OpenIddict:Clients:Web:ClientSecret", "WebAppSecret-Change-In-Production", required: true)!;
        var opsSecret = ResolveSecret("OpenIddict:Clients:OpsPortal:ClientSecret", "OpsPortalSecret-Change-In-Production", required: false);

        var webApp = await manager.FindByClientIdAsync("ies-web", cancellationToken);
        if (webApp is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = "ies-web",
                ClientSecret = webSecret,
                DisplayName = "IES Enterprise Web",
                ClientType = OpenIddictConstants.ClientTypes.Confidential,
                ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
                RedirectUris = { new Uri(webRedirectUri) },
                PostLogoutRedirectUris = { new Uri(webPostLogoutUri) },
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
        else
        {
            // Already seeded (possibly with the old published default): bring it in line with configuration.
            await EnsureSecretAsync(manager, webApp, "ies-web", webSecret, cancellationToken);
        }

        var opsApp = await manager.FindByClientIdAsync("ies-opsportal", cancellationToken);
        if (opsSecret is null)
        {
            logger.LogWarning(
                "OpenIddict: OpenIddict:Clients:OpsPortal:ClientSecret is not configured, so the 'ies-opsportal' client " +
                "was not created or rotated.");
            if (opsApp is not null
                && await manager.ValidateClientSecretAsync(opsApp, "OpsPortalSecret-Change-In-Production", cancellationToken))
            {
                logger.LogError(
                    "OpenIddict: the existing 'ies-opsportal' client still uses the publicly known default secret. " +
                    "Set OpenIddict__Clients__OpsPortal__ClientSecret to rotate it.");
            }
        }
        else if (opsApp is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = "ies-opsportal",
                ClientSecret = opsSecret,
                DisplayName = "IES Enterprise Ops Portal",
                ClientType = OpenIddictConstants.ClientTypes.Confidential,
                ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
                RedirectUris = { new Uri(opsRedirectUri) },
                PostLogoutRedirectUris = { new Uri(opsPostLogoutUri) },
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
        else
        {
            await EnsureSecretAsync(manager, opsApp, "ies-opsportal", opsSecret, cancellationToken);
        }
    }

    private string? ResolveSecret(string configKey, string developmentDefault, bool required)
    {
        var configured = configuration[configKey];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;
        if (environment.IsDevelopment())
            return developmentDefault;
        if (required)
            throw new InvalidOperationException($"{configKey} must be configured outside Development.");
        return null;
    }

    /// <summary>Sets the client's secret to <paramref name="secret"/> unless it already validates against it.</summary>
    private async Task EnsureSecretAsync(
        IOpenIddictApplicationManager manager, object application, string clientId, string secret, CancellationToken ct)
    {
        if (await manager.ValidateClientSecretAsync(application, secret, ct))
            return;

        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application, ct);
        descriptor.ClientSecret = secret;
        await manager.UpdateAsync(application, descriptor, ct);
        logger.LogWarning("OpenIddict: the secret of client '{ClientId}' was updated from configuration.", clientId);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}