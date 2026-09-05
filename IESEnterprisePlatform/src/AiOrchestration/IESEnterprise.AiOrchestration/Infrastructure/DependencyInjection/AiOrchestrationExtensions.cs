using IESEnterprise.AiOrchestration.Application.Services;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.AiOrchestration.Infrastructure.Persistence;
using IESEnterprise.AiOrchestration.Infrastructure.Persistence.Repositories;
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

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(AiOrchestrationExtensions).Assembly));

        return services;
    }
}