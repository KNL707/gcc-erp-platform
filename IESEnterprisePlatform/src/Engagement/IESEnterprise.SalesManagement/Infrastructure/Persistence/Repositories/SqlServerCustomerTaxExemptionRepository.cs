using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerCustomerTaxExemptionRepository(SalesDbContext db)
    : ICustomerTaxExemptionRepository
{
    public async Task AddAsync(CustomerTaxExemption row, CancellationToken ct = default)
    {
        await db.CustomerTaxExemptions.AddAsync(row, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CustomerTaxExemption>> ListByCustomerAsync(
        TenantId tenantId, CustomerId customerId, CancellationToken ct = default)
    {
        var results = await db.CustomerTaxExemptions
            .Where(e => EF.Property<TenantId>(e, "TenantId") == tenantId
                     && e.CustomerId == customerId)
            .OrderByDescending(e => e.ValidFrom)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }
}
