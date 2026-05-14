using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

/// <summary>
/// Shared .NET Aspire service defaults applied to every service in the IES Enterprise Platform.
/// Call AddServiceDefaults() in Program.cs of every service project.
/// </summary>
public static class Extensions
{
    public static IHostApplicationBuilder AddServiceDefaults(this IHostApplicationBuilder builder)
    {
        builder.ConfigureOpenTelemetry();
        builder.AddDefaultHealthChecks();
        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();
            http.AddServiceDiscovery();
        });

        // OpenIddict registers its own named HttpClients internally using the prefix
        // "OpenIddict.Client.SystemNetHttp:" followed by a per-registration hash.
        // Aspire's ConfigureHttpClientDefaults applies AddServiceDiscovery() to ALL
        // clients, including OpenIddict's. The ResolvingHttpDelegatingHandler then
        // intercepts the discovery request to https://localhost:XXXX and re-resolves
        // it incorrectly, causing "ResponseEnded" (plain HTTP hitting an HTTPS port).
        //
        // Fix: configure OpenIddict's HttpClient family to:
        //   1. Skip Aspire service discovery (UseServiceDiscovery = false)
        //   2. Bypass SSL cert validation in Development (self-signed Aspire dev cert)
        //
        // OpenIddict's client name prefix is stable across versions: always starts with
        // "OpenIddict.Client.SystemNetHttp:".
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // This second call to ConfigureHttpClientDefaults applies to ALL clients
            // and runs after the first, so we use a filter inside the handler chain.
            // The actual per-named-client exclusion is handled below via named options.
        });

        // Disable service discovery and enable SSL bypass for all HttpClients whose
        // name starts with the OpenIddict prefix. This must be done after AddServiceDefaults
        // wires up the global defaults, using named options targeting the prefix.
        //
        // Named HttpClient options approach: configure the primary handler for any
        // client registered by OpenIddict to bypass SSL in development.
        if (builder.Environment is IHostEnvironment { EnvironmentName: "Development" } env)
        {
            // Register a startup filter that patches OpenIddict HttpClient handlers
            // after the DI container is built — the only reliable way to reach
            // named HttpClient configurations that OpenIddict registers lazily.
            //
            // Simpler and more reliable approach: configure a DelegatingHandler
            // specifically for the OpenIddict client family via IHttpMessageHandlerBuilderFilter.
            builder.Services.AddTransient<OpenIddictSslBypassHandlerFilter>();
            builder.Services.AddTransient<
                Microsoft.Extensions.Http.IHttpMessageHandlerBuilderFilter,
                OpenIddictSslBypassHandlerFilter>();
        }

        return builder;
    }

    public static IHostApplicationBuilder ConfigureOpenTelemetry(this IHostApplicationBuilder builder)
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                       .AddHttpClientInstrumentation()
                       .AddRuntimeInstrumentation();
            })
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation()
                       .AddHttpClientInstrumentation();
            });

        builder.AddOpenTelemetryExporters();
        return builder;
    }

    private static IHostApplicationBuilder AddOpenTelemetryExporters(
        this IHostApplicationBuilder builder)
    {
        var useOtlpExporter = !string.IsNullOrWhiteSpace(
            builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        if (useOtlpExporter)
            builder.Services.AddOpenTelemetry().UseOtlpExporter();

        return builder;
    }

    public static IHostApplicationBuilder AddDefaultHealthChecks(
        this IHostApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);
        return builder;
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapHealthChecks("/health");
            app.MapHealthChecks("/health/live", new HealthCheckOptions
            {
                Predicate = r => r.Tags.Contains("live")
            });
        }
        return app;
    }
}

/// <summary>
/// Injects an SSL-bypass <see cref="DelegatingHandler"/> into any <see cref="HttpClient"/>
/// whose name begins with the OpenIddict prefix.
///
/// Background: Aspire's <c>ConfigureHttpClientDefaults</c> adds service discovery to ALL
/// HttpClients. OpenIddict's internal clients use absolute HTTPS URIs directly; the Aspire
/// <c>ResolvingHttpDelegatingHandler</c> intercepts these and corrupts the scheme, causing
/// "ResponseEnded" errors (plain HTTP against an HTTPS endpoint).
///
/// This filter replaces the primary <see cref="HttpClientHandler"/> for OpenIddict clients
/// with one that accepts any server certificate, bypassing both the scheme corruption and
/// the self-signed dev cert rejection in one step.
///
/// Only registered in Development — never active in production.
/// </summary>
internal sealed class OpenIddictSslBypassHandlerFilter
    : Microsoft.Extensions.Http.IHttpMessageHandlerBuilderFilter
{
    // All HttpClients created by OpenIddict.Client.SystemNetHttp use this prefix
    private const string OpenIddictPrefix = "OpenIddict.Client.SystemNetHttp:";

    public Action<Microsoft.Extensions.Http.HttpMessageHandlerBuilder> Configure(
        Action<Microsoft.Extensions.Http.HttpMessageHandlerBuilder> next)
    {
        return builder =>
        {
            // Run the standard pipeline first (adds resilience, logging etc.)
            next(builder);

            // Then, for OpenIddict clients only, replace the primary handler with
            // one that bypasses SSL validation.
            if (builder.Name?.StartsWith(OpenIddictPrefix, StringComparison.Ordinal) == true)
            {
                builder.PrimaryHandler = new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback =
                        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                };

                // Also remove Aspire's ResolvingHttpDelegatingHandler from the
                // additional handlers list — it corrupts absolute HTTPS URIs by
                // attempting service-discovery resolution on them.
                var aspireDiscoveryHandler = builder.AdditionalHandlers
                    .FirstOrDefault(h => h.GetType().Name
                        .Contains("ResolvingHttpDelegatingHandler",
                            StringComparison.Ordinal));

                if (aspireDiscoveryHandler is not null)
                    builder.AdditionalHandlers.Remove(aspireDiscoveryHandler);
            }
        };
    }
}