using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>FC-2 — mirrors value / currency / expected close onto SalesPipelineEntry.</summary>
public sealed class OpportunityValueChangedConsumer(
    ISalesPipelineRepository pipelineRepository,
    ILogger<OpportunityValueChangedConsumer> logger) : IConsumer<OpportunityValueChanged>
{
    public async Task Consume(ConsumeContext<OpportunityValueChanged> context)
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
            logger.LogInformation("No SalesPipelineEntry; value change not mirrored");
            return;
        }

        // Do not rewrite closed history value stamps via value-changed
        if (entry.IsWon || entry.IsLost)
        {
            logger.LogInformation("Entry closed; ignoring OpportunityValueChanged for open fields");
            return;
        }

        entry.ApplyValueDetails(
            evt.EstimatedValue ?? entry.EstimatedValue,
            evt.Currency,
            evt.ExpectedCloseDate);

        await pipelineRepository.UpdateAsync(entry, ct);
        logger.LogInformation("SalesPipelineEntry value details updated");
    }
}
