using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// CM-11 / SLS-17b — re-point commercial FKs after Customer merge. Never hard-deletes loser audit rows.
/// </summary>
public sealed class CustomerMergedSalesConsumer(
    SalesDbContext db,
    ILogger<CustomerMergedSalesConsumer> logger) : IConsumer<CustomerMerged>
{
    public async Task Consume(ConsumeContext<CustomerMerged> context)
    {
        var msg = context.Message;
        if (msg.LoserCustomerId == Guid.Empty || msg.SurvivorCustomerId == Guid.Empty)
            return;

        var loser = msg.LoserCustomerId;
        var survivor = msg.SurvivorCustomerId;
        var tenant = msg.TenantId;

        var quotes = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.Quotes
             SET CustomerId = {survivor}
             WHERE CustomerId = {loser}
               AND TenantId = {tenant}
             """);

        var orders = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.SalesOrders
             SET CustomerId = {survivor}
             WHERE CustomerId = {loser}
               AND TenantId = {tenant}
             """);

        var contracts = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.SalesContracts
             SET CustomerId = {survivor}
             WHERE CustomerId = {loser}
               AND TenantId = {tenant}
             """);

        var children = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.Customers
             SET ParentCustomerId = {survivor}
             WHERE ParentCustomerId = {loser}
               AND TenantId = {tenant}
               AND Status <> 'Merged'
             """);

        var relFrom = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.CustomerRelationships
             SET FromCustomerId = {survivor}
             WHERE FromCustomerId = {loser}
               AND TenantId = {tenant}
             """);

        var relTo = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.CustomerRelationships
             SET ToCustomerId = {survivor}
             WHERE ToCustomerId = {loser}
               AND TenantId = {tenant}
             """);

        var relSelf = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             DELETE FROM sales.CustomerRelationships
             WHERE TenantId = {tenant}
               AND FromCustomerId = ToCustomerId
             """);

        var taxRegs = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.CustomerTaxRegistrations
             SET CustomerId = {survivor}
             WHERE CustomerId = {loser}
               AND TenantId = {tenant}
             """);

        var taxEx = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.CustomerTaxExemptions
             SET CustomerId = {survivor}
             WHERE CustomerId = {loser}
               AND TenantId = {tenant}
             """);

        var creditHist = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE sales.CustomerCreditLimitHistory
             SET CustomerId = {survivor}
             WHERE CustomerId = {loser}
               AND TenantId = {tenant}
             """);

        logger.LogInformation(
            "CustomerMerged re-point Loser={Loser} Survivor={Survivor} Quotes={Quotes} Orders={Orders} Contracts={Contracts} Children={Children} RelFrom={RelFrom} RelTo={RelTo} RelSelfDeleted={RelSelf} TaxRegs={TaxRegs} TaxEx={TaxEx} CreditHist={CreditHist}",
            loser, survivor, quotes, orders, contracts, children, relFrom, relTo, relSelf, taxRegs, taxEx, creditHist);
    }
}
