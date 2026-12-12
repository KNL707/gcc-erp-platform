using System.Text.Json;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Provenance;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Sprint 2: restores <see cref="WriteProvenance"/> from MassTransit headers set by
/// <c>CrmOutboxPublisher</c> (header name <see cref="HeaderName"/>).
/// <para>
/// Registered as a global consume filter (same pattern as <see cref="TenantContextConsumeFilter{T}"/>).
/// No-ops when the header is absent. Fails loudly when provenance claims AI origin but the
/// message is not <see cref="ITenantScopedMessage"/> (wrong-tenant write risk).
/// </para>
/// </summary>
public sealed class ProvenanceRestoreConsumeFilter<T>(
    IWriteProvenanceAccessor accessor,
    ILogger<ProvenanceRestoreConsumeFilter<T>> logger) : IFilter<ConsumeContext<T>>
    where T : class
{
    public const string HeaderName = "X-Ai-Provenance-Json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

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

    public void Probe(ProbeContext context) =>
        context.CreateFilterScope("provenanceRestore");
}
