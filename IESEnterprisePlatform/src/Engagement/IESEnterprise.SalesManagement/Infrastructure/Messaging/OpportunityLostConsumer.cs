using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// Marks the SalesPipelineEntry lost when CRM marks an Opportunity ClosedLost.
/// Idempotent — duplicate deliveries and already-lost entries are no-ops.
/// </summary>
public sealed class OpportunityLostConsumer(
    ISalesPipelineRepository pipelineRepository,
    ILogger<OpportunityLostConsumer> logger) : IConsumer<OpportunityLost>
{
    public async Task Consume(ConsumeContext<OpportunityLost> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var tenantId = new TenantId(evt.TenantId);

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["TenantId"] = evt.TenantId,
            ["OpportunityId"] = evt.OpportunityId
        });

        var entry = await pipelineRepository.FindByOpportunityIdAsync(evt.OpportunityId, tenantId, ct);
        if (entry is null)
        {
            logger.LogInformation("No SalesPipelineEntry for this Opportunity; Lost not mirrored");
            return;
        }

        if (entry.IsLost && entry.ClosedAt is not null)
        {
            logger.LogInformation("Duplicate OpportunityLost delivery skipped; entry already Lost");
            return;
        }

        entry.StampClosedLost(
            evt.OccurredAt,
            evt.EstimatedValue,
            evt.Currency);

        await pipelineRepository.UpdateAsync(entry, ct);
        logger.LogInformation("SalesPipelineEntry stamped Closed Lost");
    }
}
