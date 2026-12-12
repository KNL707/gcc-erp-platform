using System.Text.Json;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Provenance;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Sprint 2: restores <see cref="WriteProvenance"/> from MassTransit headers set by
/// the CRM outbox publisher (header name <see cref="HeaderName"/>).
/// <para>
/// Registered as a global consume filter (same pattern as <see cref="TenantContextConsumeFilter{T}"/>).
/// No-ops when the header is absent. Fails loudly when provenance claims AI origin but the
/// message is not <see cref="ITenantScopedMessage"/> (wrong-tenant write risk).
/// </para>
/// </summary>
/// <typeparam name="T">The consumed message type.</typeparam>
public sealed class ProvenanceRestoreConsumeFilter<T>(
    IWriteProvenanceAccessor accessor,
    ILogger<ProvenanceRestoreConsumeFilter<T>> logger) : IFilter<ConsumeContext<T>>
    where T : class
{
    /// <summary>MassTransit header carrying serialized <see cref="WriteProvenance"/> JSON.</summary>
    public const string HeaderName = "X-Ai-Provenance-Json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Restores provenance from <see cref="HeaderName"/> when present, then invokes the next pipe.
    /// Clears the accessor after the consumer completes.
    /// </summary>
    /// <param name="context">The consume context.</param>
    /// <param name="next">The remainder of the consume pipeline.</param>
    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        WriteProvenance? restored = null;

        if (context.Headers.TryGetHeader(HeaderName, out var raw) && raw is not null)
        {
            var json = raw as string ?? raw.ToString();
            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    restored = JsonSerializer.Deserialize<WriteProvenance>(json, JsonOptions);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex,
                        "ProvenanceRestoreConsumeFilter: failed to deserialize {Header} for {MessageType}",
                        HeaderName, typeof(T).Name);
                }
            }
        }

        if (restored is not null && restored.IsAiOrSystemWithParent)
        {
            if (context.Message is not ITenantScopedMessage)
            {
                throw new InvalidOperationException(
                    $"ProvenanceRestoreConsumeFilter: AI/system provenance present on message type " +
                    $"'{typeof(T).Name}' but it does not implement ITenantScopedMessage — refusing to proceed.");
            }

            accessor.Set(restored);
            logger.LogDebug(
                "ProvenanceRestoreConsumeFilter: restored Origin={Origin} CorrelationId={CorrelationId} for {MessageType}",
                restored.Origin, restored.CorrelationId, typeof(T).Name);
        }

        try
        {
            await next.Send(context);
        }
        finally
        {
            if (restored is not null)
                accessor.Clear();
        }
    }

    /// <summary>Describes this filter for MassTransit's diagnostic probe output.</summary>
    /// <param name="context">The probe context.</param>
    public void Probe(ProbeContext context) =>
        context.CreateFilterScope("provenanceRestore");
}
