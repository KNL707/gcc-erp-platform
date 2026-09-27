namespace IESEnterprise.Api.Infrastructure;

/// <summary>
/// ADR-012: WhatsApp template/analytics cache uses IDistributedCache (Redis),
/// not IMemoryCache. Aspire injects ConnectionStrings:redis when AppHost runs.
/// Call <see cref="AddWhatsAppDistributedCache"/> once from Program.cs near
/// AddMemoryCache / AddCampaignManagement.
/// </summary>
public static class WhatsAppDistributedCacheRegistration
{
    public static IServiceCollection AddWhatsAppDistributedCache(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var redisCs = configuration.GetConnectionString("redis");
        if (!string.IsNullOrWhiteSpace(redisCs))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisCs;
                options.InstanceName = "ies:";
            });
        }
        else
        {
            // Local/dev without Aspire Redis — process-local only; OK for single-instance
            services.AddDistributedMemoryCache();
        }

        return services;
    }
}
