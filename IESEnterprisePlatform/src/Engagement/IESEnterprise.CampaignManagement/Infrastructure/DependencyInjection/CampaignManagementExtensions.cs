using FluentValidation;
using IESEnterprise.CampaignManagement.Application.Handlers;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Application.Validators;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Infrastructure.Configuration;
using IESEnterprise.CampaignManagement.Infrastructure.Messaging;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;
using IESEnterprise.CampaignManagement.Infrastructure.Services;
using IESEnterprise.Platform.Multitenancy;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;


namespace IESEnterprise.CampaignManagement.Infrastructure.DependencyInjection;

public static class CampaignManagementExtensions
{
    /// <summary>
    /// Registers all Campaign Management services, repositories, DbContext, validators,
    /// and workflow execution infrastructure.
    ///
    /// FIX for Known Issue #1 (Master Handoff §11):
    /// Uses ITenantContext.CurrentTenantSlug + ITenantConnectionResolver.Resolve(slug, "marketing")
    /// instead of configuration.GetConnectionString() fallback.
    /// Aligned with SalesManagement DI registration pattern.
    ///
    /// ITenantConnectionResolver.Resolve() takes TWO string args: (tenantSlug, contextName).
    /// </summary>
    public static IServiceCollection AddCampaignManagement(
        this IServiceCollection services,
        IConfiguration configuration)

    {
        // DbContext — per-request tenant connection resolution (ADR-001 Silo pattern)
        services.AddDbContext<MarketingDbContext>((sp, options) =>
        {
            var tenantContext = sp.GetRequiredService<ITenantContext>();
            var connResolver = sp.GetRequiredService<ITenantConnectionResolver>();

            // FIXED (was silent fallback to ConnectionStrings:Platform) — see the
            // identical fix and full explanation in CustomerRelationshipExtensions.cs.
            // Same bug, same root cause, same fix: fail loudly instead of silently
            // connecting every unresolved consumer-triggered write to
            // IES_Enterprise_Model regardless of the actual tenant.
            var connString = tenantContext.IsResolved
                ? connResolver.Resolve(tenantContext.CurrentTenantSlug, "marketing")
                : throw new InvalidOperationException(
                    "MarketingDbContext was constructed with no resolved ITenantContext. " +
                    "See RLS_Session_1_5_Tenant_Context_For_Consumers.md — this must not " +
                    "silently fall back to ConnectionStrings:Platform.");

            options.UseSqlServer(connString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "marketing"));

            // FIXED — Session 2 finding: PoolTenantConnectionInterceptor was
            // never attached here at all, meaning every Campaign Management
            // request against a Pool-tenant connection opened with
            // SESSION_CONTEXT('TenantId') unset. Matches
            // CustomerRelationshipExtensions.cs's registration exactly — both
            // interceptors always attached (harmless no-op for Isolated-tier
            // connections per PoolTenantConnectionInterceptor's own doc
            // comment; not conditional on tier).
            options.AddInterceptors(
                new TenantReadOnlySaveChangesInterceptor(
                    tenantContext, sp.GetRequiredService<ITenantStore>()),
                new PoolTenantConnectionInterceptor(
                    tenantContext,
                    sp.GetRequiredService<ILoggerFactory>().CreateLogger<PoolTenantConnectionInterceptor>()));
        });

        services.Configure<SmtpSettings>(configuration.GetSection(SmtpSettings.SectionName));

        // Infrastructure services — scoped (same lifetime as DbContext/request)
        services.AddScoped<CampaignOutboxDispatcher>();
        services.AddScoped<CampaignResponseRecordedPublisher>();
        services.AddHostedService<CampaignOutboxPublisher>();
        // NEW — Session 2 (Send Engine): separate worker from
        // CampaignOutboxPublisher on purpose. Outbox delivery has its own
        // MaxAttempts/retry semantics that don't apply to campaign sends, and
        // keeping them as two hosted services means a stuck/slow batch of
        // sends can't block outbox event delivery for unrelated tenants (or
        // vice versa).
        services.AddHostedService<CampaignSendWorker>();
        services.AddScoped<ISdrNotificationService, SdrNotificationService>();
        services.AddScoped<ISdrNotificationRepository, SqlServerSdrNotificationRepository>();
        //services.AddScoped<IEmailDispatcher, SmtpEmailDispatcher>();
        services.AddScoped<IContactEmailResolver, ContactEmailResolver>();
        services.AddScoped<IEmailTemplateRenderer, EmailTemplateRenderer>();
        
        services.AddScoped<IContactTagService, StubContactTagService>();

        // Repository registrations — implementations ONLY (interfaces in Domain/Ports/Repositories/)
        services.AddScoped<ICampaignSegmentRepository, SqlServerCampaignSegmentRepository>();
        services.AddScoped<ISingleSendCampaignRepository, SqlServerSingleSendCampaignRepository>();
        services.AddScoped<IWorkflowCampaignRepository, SqlServerWorkflowCampaignRepository>();
        services.AddScoped<ICampaignEnrollmentRepository, SqlServerCampaignEnrollmentRepository>();
        services.AddScoped<ICampaignResponseRepository, SqlServerCampaignResponseRepository>();
        services.AddScoped<IEmailTemplateRepository, SqlServerEmailTemplateRepository>();
        services.AddScoped<ICampaignSendAttemptRepository, SqlServerCampaignSendAttemptRepository>();

        services.Configure<ResendOptions>(configuration.GetSection(ResendOptions.SectionName));
        services.Configure<TrackingSyncOptions>(configuration.GetSection(TrackingSyncOptions.SectionName));
        services.AddSingleton<ResendRateLimiter>();

        services.AddHttpClient("Resend", (sp, client) =>
        {
            var o = sp.GetRequiredService<IOptions<ResendOptions>>().Value;
            client.BaseAddress = new Uri("https://api.resend.com/");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);
        });
        services.AddHttpClient("TrackingBridge", (sp, client) =>
        {
            var o = sp.GetRequiredService<IOptions<TrackingSyncOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(o.WorkerUrl)) client.BaseAddress = new Uri(o.WorkerUrl);
        });

        // Provider chosen at resolve time from config — Smtp stays the default.
        //services.AddScoped<IEmailDispatcher>(sp =>
        //    string.Equals(sp.GetRequiredService<IConfiguration>()["Email:Provider"], "Resend",
        //                  StringComparison.OrdinalIgnoreCase)
        //        ? ActivatorUtilities.CreateInstance<ResendEmailDispatcher>(sp)
        //        : ActivatorUtilities.CreateInstance<SmtpEmailDispatcher>(sp));

        services.AddScoped<IEmailDispatcher>(sp =>
        {
            var provider = sp.GetRequiredService<IConfiguration>()["Email:Provider"];
            sp.GetRequiredService<ILoggerFactory>().CreateLogger("EmailProvider")
              .LogWarning("Email:Provider resolved to '{Provider}'", provider ?? "(null)");
            return string.Equals(provider, "Resend", StringComparison.OrdinalIgnoreCase)
                ? ActivatorUtilities.CreateInstance<ResendEmailDispatcher>(sp)
                : ActivatorUtilities.CreateInstance<SmtpEmailDispatcher>(sp);
        });

        services.AddHostedService<TrackingSyncWorker>();   // self-disables unless TrackingSync:Enabled

        // FluentValidation — register all validators from this assembly
        services.AddValidatorsFromAssemblyContaining<CreateCampaignSegmentValidator>();

        // MediatR handlers — registered via assembly scan
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(CampaignManagementExtensions).Assembly));

        return services;
    }

    /// <summary>
    /// Registers the WorkflowStepExecutor MassTransit consumer.
    /// Called inside the AddMassTransit() configurator in Program.cs / AppHost,
    /// AFTER AddCampaignManagement() — this follows the MassTransit-before-context
    /// registration order (rule 5.16 inverse: consumer registration is additive here
    /// because MassTransit is already configured at the call site).
    ///
    /// Usage in Program.cs:
    ///   builder.Services.AddMassTransit(x =>
    ///   {
    ///       x.AddCampaignManagementConsumers();
    ///       x.UsingRabbitMq(...);
    ///   });
    /// </summary>
    public static IBusRegistrationConfigurator AddCampaignManagementConsumers(
        this IBusRegistrationConfigurator configurator)
    {
        configurator.AddConsumer<WorkflowStepExecutor>();
        return configurator;
    }
}