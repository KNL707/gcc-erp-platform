using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>SLS-17b — re-point Quote/SalesOrder CustomerId after Customer merge.</summary>
public sealed class CustomerMergedSalesConsumer(
    SalesDbContext db,
    ILogger<CustomerMergedSalesConsumer> logger) : IConsumer<CustomerMerged>
{
    public async Task Consume(ConsumeContext<CustomerMerged> context)
    {
        var msg = context.Message;
        if (msg.LoserCustomerId == Guid.Empty || msg.SurvivorCustomerId == Guid.Empty)
            return;

        var quotes = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.Quotes
             SET CustomerId = {msg.SurvivorCustomerId}
             WHERE CustomerId = {msg.LoserCustomerId}
               AND TenantId = {msg.TenantId}
             """);

        var orders = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.SalesOrders
             SET CustomerId = {msg.SurvivorCustomerId}
             WHERE CustomerId = {msg.LoserCustomerId}
               AND TenantId = {msg.TenantId}
             """);

        logger.LogInformation(
            "CustomerMerged re-point Loser={Loser} Survivor={Survivor} Quotes={Quotes} Orders={Orders}",
            msg.LoserCustomerId, msg.SurvivorCustomerId, quotes, orders);
    }
}
