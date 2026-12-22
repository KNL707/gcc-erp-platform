using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerCustomerCreditLimitHistoryRepository(SalesDbContext db)
    : ICustomerCreditLimitHistoryRepository
{
    public async Task AddAsync(CustomerCreditLimitHistory row, CancellationToken ct = default)
    {
        await db.CustomerCreditLimitHistory.AddAsync(row, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task CloseOpenAsync(
        TenantId tenantId, CustomerId customerId, DateTimeOffset effectiveTo, CancellationToken ct = default)
    {
        var openRows = await db.CustomerCreditLimitHistory
            .Where(h => EF.Property<TenantId>(h, "TenantId") == tenantId
                     && h.CustomerId == customerId
                     && h.EffectiveTo == null)
            .ToListAsync(ct);

        if (openRows.Count == 0)
            return;

        foreach (var row in openRows)
        {
            row.Close(effectiveTo);
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CustomerCreditLimitHistory>> ListByCustomerAsync(
        TenantId tenantId, CustomerId customerId, CancellationToken ct = default)
    {
        var results = await db.CustomerCreditLimitHistory
            .Where(h => EF.Property<TenantId>(h, "TenantId") == tenantId
                     && h.CustomerId == customerId)
            .OrderByDescending(h => h.EffectiveFrom)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }
}
