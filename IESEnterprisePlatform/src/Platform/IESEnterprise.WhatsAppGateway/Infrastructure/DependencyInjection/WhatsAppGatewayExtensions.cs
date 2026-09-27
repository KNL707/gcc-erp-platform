using IESEnterprise.WhatsAppGateway.Domain.Ports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace IESEnterprise.WhatsAppGateway.Infrastructure.DependencyInjection;

public static class WhatsAppGatewayExtensions
{
    /// <summary>
    /// Registers the WhatsApp gateway. Call this in Api's Program.cs
    /// AFTER AddMassTransit() per rule 5.16, alongside the other bounded-
    /// context AddXxx() calls, even though this project has no MassTransit
    /// dependency itself — kept consistent with the project's established
    /// registration ordering convention rather than being a special case.
    /// </summary>
    public static IServiceCollection AddWhatsAppGateway(this IServiceCollection services)
    {
        services.AddScoped<WhatsAppTenantConfigResolver>();
        services.AddScoped<IWhatsAppProvider, MetaWhatsAppBusinessProvider>();
        services.AddHttpClient("meta-graph");
        services.AddScoped<IWhatsAppTemplateGateway, MetaWhatsAppTemplateGateway>();

        services.AddHttpClient("MetaWhatsAppCloudApi", http =>
        {
            http.Timeout = Timeout.InfiniteTimeSpan; // let the resilience pipeline own timeout, not HttpClient itself
        })
            // EXPLICIT resilience pipeline, not the Aspire-injected default.
            // The AI Assist session (v16 §10.3, bugs #8 and #9) hit this
            // exact trap TWICE with Ollama's HttpClient: Aspire's default
            // 10s/30s resilience handlers silently apply to any
            // IHttpClientFactory-created client unless explicitly removed,
            // and simply ADDING a custom pipeline without calling
            // RemoveAllResilienceHandlers() first results in BOTH pipelines
            // firing simultaneously (confirmed via log analysis in that
            // session). Applying that lesson here proactively rather than
            // rediscovering it a third time.
            .RemoveAllResilienceHandlers()
            .AddResilienceHandler("whatsapp-cloud-api", static builder =>
            {
                builder.AddTimeout(TimeSpan.FromSeconds(15));
                builder.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 2,
                    BackoffType = Polly.DelayBackoffType.Exponential,
                    Delay = TimeSpan.FromMilliseconds(500)
                });
            });

        return services;
    }
}