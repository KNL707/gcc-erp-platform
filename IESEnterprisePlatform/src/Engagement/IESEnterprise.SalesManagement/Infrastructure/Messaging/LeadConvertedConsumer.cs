using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// Creates a SalesPipelineEntry when a Lead is converted to an Opportunity.
/// EstimatedValue/ReadinessScore/PurchaseLikelihood come from the LeadConverted
/// payload; EstimatedValue falls back to 0 when the lead had no value.
/// </summary>
public sealed class LeadConvertedConsumer(
    ISalesPipelineRepository pipelineRepository,
    IMediator mediator,
    ILogger<LeadConvertedConsumer> logger) : IConsumer<LeadConverted>
{
    public async Task Consume(ConsumeContext<LeadConverted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var tenantId = new TenantId(evt.TenantId);

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["TenantId"] = evt.TenantId,
            ["OpportunityId"] = evt.OpportunityId
        });

        // Idempotency guard — outbox delivery is at-least-once.
        var existing = await pipelineRepository.FindByOpportunityIdAsync(evt.OpportunityId, tenantId, ct);
        if (existing is not null)
        {
            logger.LogInformation("Duplicate LeadConverted delivery skipped; SalesPipelineEntry already exists");
            return;
        }

        // Account name is display-only; failure degrades the entry, doesn't block it.
        var accountName = evt.AccountId.ToString();
        try
        {
            var account = await mediator.Send(new SystemGetAccountQuery(evt.TenantId, evt.AccountId), ct);
            if (account is not null) accountName = account.Name;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Account {AccountId} lookup failed; pipeline entry will show the account ID instead of its name",
                evt.AccountId);
        }

        var entry = SalesPipelineEntry.CreateFromLeadQualified(
            tenantId, evt.OpportunityId, evt.AccountId, evt.BusinessUnitId,
            accountName, evt.Title, estimatedValue: evt.EstimatedValue ?? 0m,
            readinessScore: evt.ReadinessScore, purchaseLikelihood: evt.PurchaseLikelihood);

        await pipelineRepository.AddAsync(entry, ct);

        logger.LogInformation("SalesPipelineEntry created for Account {AccountId}", evt.AccountId);
    }
}