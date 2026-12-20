using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// SLS-17a gap-fix — re-point Quote / SalesOrder AccountId after CRM Account merge.
/// </summary>
public sealed class AccountMergedSalesConsumer(
    SalesDbContext db,
    ILogger<AccountMergedSalesConsumer> logger) : IConsumer<AccountMerged>
{
    public async Task Consume(ConsumeContext<AccountMerged> context)
    {
        var msg = context.Message;
        if (msg.LoserAccountId == Guid.Empty || msg.SurvivorAccountId == Guid.Empty)
            return;
        if (msg.LoserAccountId == msg.SurvivorAccountId)
            return;

        var quotes = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.Quotes
             SET AccountId = {msg.SurvivorAccountId}
             WHERE AccountId = {msg.LoserAccountId}
               AND TenantId = {msg.TenantId}
             """);

        var orders = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.SalesOrders
             SET AccountId = {msg.SurvivorAccountId}
             WHERE AccountId = {msg.LoserAccountId}
               AND TenantId = {msg.TenantId}
             """);

        logger.LogInformation(
            "AccountMerged Sales re-point Loser={Loser} Survivor={Survivor} Quotes={Quotes} Orders={Orders}",
            msg.LoserAccountId, msg.SurvivorAccountId, quotes, orders);
    }
}
