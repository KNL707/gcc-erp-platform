using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// Creates a SalesPipelineEntry for Opportunities that did not come from lead
/// conversion (decision D6: direct creates appear in the forecast).
/// Idempotent on (TenantId, OpportunityId). LeadConvertedConsumer may also fire
/// for converted leads — whichever arrives second skips cleanly. Unique-index
/// races are treated as "already exists".
/// </summary>
public sealed class OpportunityCreatedConsumer(
    ISalesPipelineRepository pipelineRepository,
    IMediator mediator,
    ILogger<OpportunityCreatedConsumer> logger) : IConsumer<OpportunityCreated>
{
    public async Task Consume(ConsumeContext<OpportunityCreated> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var tenantId = new TenantId(evt.TenantId);

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["TenantId"] = evt.TenantId,
            ["OpportunityId"] = evt.OpportunityId
        });

        var existing = await pipelineRepository.FindByOpportunityIdAsync(evt.OpportunityId, tenantId, ct);
        if (existing is not null)
        {
            logger.LogInformation(
                "Duplicate OpportunityCreated delivery skipped; SalesPipelineEntry already exists");
            return;
        }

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
            tenantId,
            evt.OpportunityId,
            evt.AccountId,
            evt.BusinessUnitId,
            accountName,
            evt.Title,
            estimatedValue: evt.EstimatedValue ?? 0m);

        try
        {
            await pipelineRepository.AddAsync(entry, ct);
            logger.LogInformation(
                "SalesPipelineEntry created from OpportunityCreated for Account {AccountId}", evt.AccountId);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Concurrent LeadConverted / OpportunityCreated — unique index on
            // (TenantId, OpportunityId). Treat as already exists.
            logger.LogInformation(
                "SalesPipelineEntry unique-index race for Opportunity {OpportunityId}; treating as already exists",
                evt.OpportunityId);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        // SQL Server unique constraint / index violation numbers.
        var msg = ex.InnerException?.Message ?? ex.Message;
        return msg.Contains("2627", StringComparison.Ordinal)
            || msg.Contains("2601", StringComparison.Ordinal)
            || msg.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase);
    }
}
