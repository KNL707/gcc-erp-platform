using FluentValidation;
using IESEnterprise.CampaignManagement.Application.Behaviors;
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
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;

namespace IESEnterprise.CampaignManagement.Infrastructure.DependencyInjection;

public static class CampaignManagementExtensions
{
    public static IServiceCollection AddCampaignManagement(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<MarketingDbContext>((sp, options) =>
        {
            var tenantContext = sp.GetRequiredService<ITenantContext>();
            var connResolver = sp.GetRequiredService<ITenantConnectionResolver>();

            var connString = tenantContext.IsResolved
                ? connResolver.Resolve(tenantContext.CurrentTenantSlug, "marketing")
                : throw new InvalidOperationException(
                    "MarketingDbContext was constructed with no resolved ITenantContext. " +
                    "See RLS_Session_1_5_Tenant_Context_For_Consumers.md — this must not " +
                    "silently fall back to ConnectionStrings:Platform.");

            options.UseSqlServer(connString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "marketing"));

            options.AddInterceptors(
                new TenantReadOnlySaveChangesInterceptor(
                    tenantContext, sp.GetRequiredService<ITenantStore>()),
                new PoolTenantConnectionInterceptor(
                    tenantContext,
                    sp.GetRequiredService<ILoggerFactory>().CreateLogger<PoolTenantConnectionInterceptor>()));
        });

        services.Configure<SmtpSettings>(configuration.GetSection(SmtpSettings.SectionName));

        // CAM-BUDGET-6
        services.Configure<CampaignBudgetOptions>(configuration.GetSection(CampaignBudgetOptions.SectionName));
        services.AddScoped<ICampaignBudgetLimitService, CampaignBudgetLimitService>();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(CampaignBudgetHardLimitBehavior<,>));

        services.AddScoped<CampaignOutboxDispatcher>();
        services.AddScoped<CampaignResponseRecordedPublisher>();
        services.AddHostedService<CampaignOutboxPublisher>();
        services.AddHostedService<CampaignSendWorker>();
        services.AddScoped<ISdrNotificationService, SdrNotificationService>();
        services.AddScoped<ISdrNotificationRepository, SqlServerSdrNotificationRepository>();
        services.AddScoped<IContactEmailResolver, ContactEmailResolver>();
        services.AddScoped<IEmailTemplateRenderer, EmailTemplateRenderer>();
        services.AddScoped<IContactTagService, StubContactTagService>();

        services.AddScoped<WhatsAppTemplateCacheService>();

        services.AddScoped<ICampaignSegmentRepository, SqlServerCampaignSegmentRepository>();
        services.AddScoped<ISingleSendCampaignRepository, SqlServerSingleSendCampaignRepository>();
        services.AddScoped<IWorkflowCampaignRepository, SqlServerWorkflowCampaignRepository>();
        services.AddScoped<ICampaignEnrollmentRepository, SqlServerCampaignEnrollmentRepository>();
        services.AddScoped<ICampaignResponseRepository, SqlServerCampaignResponseRepository>();
        services.AddScoped<IEmailTemplateRepository, SqlServerEmailTemplateRepository>();
        services.AddScoped<ICampaignSendAttemptRepository, SqlServerCampaignSendAttemptRepository>();
        // CAM-BUDGET-1
        services.AddScoped<ICampaignSpendItemRepository, SqlServerCampaignSpendItemRepository>();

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

        services.AddScoped<IEmailDispatcher>(sp =>
        {
            var provider = sp.GetRequiredService<IConfiguration>()["Email:Provider"];
            sp.GetRequiredService<ILoggerFactory>().CreateLogger("EmailProvider")
              .LogWarning("Email:Provider resolved to '{Provider}'", provider ?? "(null)");
            return string.Equals(provider, "Resend", StringComparison.OrdinalIgnoreCase)
                ? ActivatorUtilities.CreateInstance<ResendEmailDispatcher>(sp)
                : ActivatorUtilities.CreateInstance<SmtpEmailDispatcher>(sp);
        });

        services.AddHostedService<TrackingSyncWorker>();

        services.AddValidatorsFromAssemblyContaining<CreateCampaignSegmentValidator>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(CampaignManagementExtensions).Assembly));

        return services;
    }

    public static IBusRegistrationConfigurator AddCampaignManagementConsumers(
        this IBusRegistrationConfigurator configurator)
    {
        configurator.AddConsumer<WorkflowStepExecutor>();
        return configurator;
    }
}
