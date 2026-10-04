using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// FC-3 — probability comes from IStageProbabilityResolver (config / seed), not a hardcoded dictionary.
/// </summary>
public sealed class OpportunityStageAdvancedConsumer(
    ISalesPipelineRepository pipelineRepository,
    IStageProbabilityResolver probabilityResolver,
    ILogger<OpportunityStageAdvancedConsumer> logger)
    : IConsumer<OpportunityStageAdvanced>
{
    public async Task Consume(ConsumeContext<OpportunityStageAdvanced> context)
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
            logger.LogInformation(
                "No SalesPipelineEntry for this Opportunity; stage change to '{NewStatus}' not mirrored",
                evt.NewStatus);
            return;
        }

        if (evt.NewStatus.StartsWith("Closed", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogDebug("Closed stage '{NewStatus}' handled by its own consumer; skipping", evt.NewStatus);
            return;
        }

        var (probability, isApproved) = await probabilityResolver.ResolveAsync(
            tenantId, entry.BusinessUnitId, evt.NewStatus, ct);

        var estimatedValue = evt.EstimatedValue ?? entry.EstimatedValue;
        entry.UpdateStage(evt.NewStatus, probability, estimatedValue);
        await pipelineRepository.UpdateAsync(entry, ct);

        logger.LogInformation(
            "SalesPipelineEntry stage updated to '{NewStatus}' ({Probability}%; approved={IsApproved})",
            evt.NewStatus, probability, isApproved);
    }
}
