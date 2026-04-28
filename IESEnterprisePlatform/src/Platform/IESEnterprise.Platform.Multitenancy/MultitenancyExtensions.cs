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
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddMultitenancy(this IServiceCollection services)
    {
        // ITenantContext — scoped, one per HTTP request
        // TenantContext is registered as both the interface and the concrete type
        // so TenantResolutionMiddleware can access the internal Resolve() method
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        // Schema resolver — singleton, stateless, reads from ContextRegistry
        services.AddSingleton<ITenantSchemaResolver, TenantSchemaResolver>();

        // Connection resolver — singleton with in-process cache
        // Phase 1: Silo only. Replace with HybridTenantConnectionResolver in Phase 2.
        services.AddMemoryCache();
        services.AddSingleton<ITenantConnectionResolver, SiloTenantConnectionResolver>();

        return services;
    }

    /// <summary>
    /// Adds the TenantResolutionMiddleware to the ASP.NET Core request pipeline.
    /// Must be called after UseAuthentication() and before UseAuthorization().
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The application builder for chaining.</returns>
    public static IApplicationBuilder UseTenantResolution(this IApplicationBuilder app) =>
        app.UseMiddleware<TenantResolutionMiddleware>();
}
