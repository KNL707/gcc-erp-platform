using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Dependency injection registration for the Platform.Multitenancy layer.
/// Call AddMultitenancy() in Program.cs before any bounded context registration.
/// Call UseTenantResolution() in the middleware pipeline immediately after UseAuthentication().
/// </summary>
public static class MultitenancyExtensions
{
    /// <summary>
    /// Registers all multitenancy services into the DI container.
    /// </summary>
    public static IServiceCollection AddMultitenancy(this IServiceCollection services)
    {
        // ITenantContext — scoped, one per HTTP request
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        // Schema resolver — singleton, stateless, reads from ContextRegistry
        services.AddSingleton<ITenantSchemaResolver, TenantSchemaResolver>();

        // Connection resolver — SCOPED (not Singleton) because HybridTenantConnectionResolver
        // depends on ITenantStore which is Scoped. A Singleton cannot consume a Scoped
        // service — .NET DI rejects this as a captive dependency at startup validation.
        // HybridTenantConnectionResolver handles both Isolated-tier (Silo) and Standard-tier (Pool) tenants.
        services.AddMemoryCache();
        services.AddScoped<ITenantConnectionResolver, HybridTenantConnectionResolver>();

        return services;
    }

    /// <summary>
    /// Adds the TenantResolutionMiddleware to the ASP.NET Core request pipeline.
    /// Must be called after UseAuthentication() and before UseAuthorization().
    /// </summary>
    public static IApplicationBuilder UseTenantResolution(this IApplicationBuilder app) =>
        app.UseMiddleware<TenantResolutionMiddleware>();
}