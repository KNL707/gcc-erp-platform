using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// Updates SalesPipelineEntry.AccountId / AccountName when CRM reassigns an
/// Opportunity after an Account merge (OpportunityReassigned).
/// </summary>
public sealed class OpportunityReassignedConsumer(
    ISalesPipelineRepository pipelineRepository,
    IMediator mediator,
    ILogger<OpportunityReassignedConsumer> logger) : IConsumer<OpportunityReassigned>
{
    public async Task Consume(ConsumeContext<OpportunityReassigned> context)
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
                "No SalesPipelineEntry for this Opportunity; Account reassignment not mirrored");
            return;
        }

        var accountName = evt.NewAccountId.ToString();
        try
        {
            var account = await mediator.Send(
                new SystemGetAccountQuery(evt.TenantId, evt.NewAccountId), ct);
            if (account is not null) accountName = account.Name;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Account {AccountId} lookup failed after reassignment; using account ID as display name",
                evt.NewAccountId);
        }

        entry.UpdateAccount(evt.NewAccountId, accountName);
        await pipelineRepository.UpdateAsync(entry, ct);

        logger.LogInformation(
            "SalesPipelineEntry AccountId updated to {NewAccountId}", evt.NewAccountId);
    }
}
