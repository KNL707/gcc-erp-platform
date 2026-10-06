using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

public sealed class OpportunityWonConsumer(
    ISalesPipelineRepository pipelineRepository,
    ILogger<OpportunityWonConsumer> logger) : IConsumer<OpportunityWon>
{
    public async Task Consume(ConsumeContext<OpportunityWon> context)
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
            logger.LogInformation("No SalesPipelineEntry for this Opportunity; Won not mirrored");
            return;
        }

        if (entry.IsWon && entry.ClosedAt is not null)
        {
            logger.LogInformation("Duplicate OpportunityWon delivery skipped; entry already Won");
            return;
        }

        entry.StampClosedWon(
            evt.OccurredAt,
            evt.EstimatedValue ?? entry.EstimatedValue,
            evt.Currency ?? entry.Currency);

        await pipelineRepository.UpdateAsync(entry, ct);
        logger.LogInformation("SalesPipelineEntry stamped Closed Won");
    }
}
