using IESEnterprise.Reporting.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.Reporting;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the reporting pipeline. Call once from Program.cs.
    /// Report definitions and handlers are discovered via the assemblies
    /// already loaded into the AppDomain (or explicitly registered).
    /// </summary>
    public static IServiceCollection AddReporting(this IServiceCollection services)
    {
        services.AddSingleton<IReportRegistry>(sp =>
        {
            var defs = sp.GetServices<IReportDefinition>();
            return new ReportRegistry(defs);
        });

        services.AddScoped<ReportExecutionService>();

        return services;
    }

    /// <summary>
    /// Registers a concrete report definition + its handler together.
    /// Prefer this over manual AddSingleton/AddScoped pairs.
    /// </summary>
    public static IServiceCollection AddReport<TDefinition, THandler>(this IServiceCollection services)
        where TDefinition : class, IReportDefinition
        where THandler : class, IReportHandler
    {
        services.AddSingleton<IReportDefinition, TDefinition>();
        services.AddScoped<IReportHandler, THandler>();
        return services;
    }
}
