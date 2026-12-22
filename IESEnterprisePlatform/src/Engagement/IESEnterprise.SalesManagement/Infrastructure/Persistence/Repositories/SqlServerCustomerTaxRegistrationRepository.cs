using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerCustomerTaxRegistrationRepository(SalesDbContext db)
    : ICustomerTaxRegistrationRepository
{
    public async Task AddAsync(CustomerTaxRegistration row, CancellationToken ct = default)
    {
        await db.CustomerTaxRegistrations.AddAsync(row, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CustomerTaxRegistration>> ListByCustomerAsync(
        TenantId tenantId, CustomerId customerId, CancellationToken ct = default)
    {
        var results = await db.CustomerTaxRegistrations
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId
                     && r.CustomerId == customerId)
            .OrderByDescending(r => r.ValidFrom)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }
}
