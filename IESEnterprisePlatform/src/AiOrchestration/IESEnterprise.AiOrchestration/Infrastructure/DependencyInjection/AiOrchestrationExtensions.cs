using IESEnterprise.AiOrchestration.Application.Services;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.AiOrchestration.Infrastructure.Hosting;
using IESEnterprise.AiOrchestration.Infrastructure.Persistence;
using IESEnterprise.AiOrchestration.Infrastructure.Persistence.Repositories;
using IESEnterprise.AiOrchestration.Infrastructure.Telemetry;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.AiOrchestration.Infrastructure.DependencyInjection;

public static class AiOrchestrationExtensions
{
    public static IServiceCollection AddAiOrchestration(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAiOrchestrationDbContextResolver, AiOrchestrationDbContextResolver>();
        services.AddScoped<IAiWorkflowRunRepository, SqlServerAiWorkflowRunRepository>();
        services.AddScoped<GoalToWorkflowFeature>();

        // P3-04: structured AI telemetry (feature/provider/model/tokens/latency/feedback).
        // Prefer this over NullAiTelemetrySink when the aiorch schema is available.
        services.AddScoped<IAiTelemetrySink, EfAiTelemetrySink>();

        // P4-03: per-tenant daily token cap, read from the telemetry table above.
        services.AddScoped<IAiUsageLedger, EfAiUsageLedger>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(AiOrchestrationExtensions).Assembly));

        // P2-02: stuck-Executing reaper (option A — per active tenant via ITenantStore).
        services.Configure<AiWorkflowReaperOptions>(
            configuration.GetSection(AiWorkflowReaperOptions.SectionName));
        services.AddHostedService<AiWorkflowRunReaper>();

        return services;
    }
}
