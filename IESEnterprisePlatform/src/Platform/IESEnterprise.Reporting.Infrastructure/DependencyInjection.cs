using IESEnterprise.Reporting.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.Reporting.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddReportingInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IReportExporter, CsvReportExporter>();
        services.AddSingleton<IReportExporter, XlsxReportExporter>();
        services.AddSingleton<IReportExporter, PdfReportExporter>();
        services.AddScoped<IReportAuditWriter, ReportAuditWriter>();
        return services;
    }
}
