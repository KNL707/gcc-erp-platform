using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Resolves ITenantContext for the current consume scope, from any message
/// implementing ITenantScopedMessage, before the consumer runs.
///
/// IMPORTANT: constrained only to `where T : class` — NOT `where T : ITenantScopedMessage`.
/// Registered globally via UseConsumeFilter(typeof(TenantContextConsumeFilter&lt;&gt;), ctx),
/// MassTransit attempts to construct this closed generic for EVERY message type on the
/// bus, including platform-scoped events (TenantSubmittedForApproval, TenantSuspended,
/// etc.) that never implement ITenantScopedMessage. A CLR generic constraint on the
/// interface fails hard at bus-build time for those types — this was confirmed via a
/// TypeLoadException on startup. The interface check now happens at runtime instead,
/// inside Send(), so the filter safely no-ops for every message that isn't tenant-scoped.
/// </summary>
public sealed class TenantContextConsumeFilter<T>(
    ITenantContext tenantContext,
    ITenantStore tenantStore) : IFilter<ConsumeContext<T>>
    where T : class
{
    /// <summary>
    /// Resolves the tenant context for any message implementing ITenantScopedMessage, before
    /// </summary>
    /// <param name="context"></param>
    /// <param name="next"></param>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        if (context.Message is ITenantScopedMessage scopedMessage && !tenantContext.IsResolved)
        {
            var tenantId = new TenantId(scopedMessage.TenantId);
            var summary = await tenantStore.FindByIdAsync(tenantId, context.CancellationToken)
                ?? throw new InvalidOperationException(
                    $"TenantContextConsumeFilter: no active tenant found for TenantId " +
                    $"'{scopedMessage.TenantId}' — cannot resolve tenant context for " +
                    $"message type '{typeof(T).Name}'.");

            ((TenantContext)tenantContext).Resolve(tenantId, summary.Slug);
        }

        await next.Send(context);
    }

    /// <summary>Describes this filter for MassTransit's diagnostic probe output.</summary>
    public void Probe(ProbeContext context) =>
        context.CreateFilterScope("tenantContextResolver");
}