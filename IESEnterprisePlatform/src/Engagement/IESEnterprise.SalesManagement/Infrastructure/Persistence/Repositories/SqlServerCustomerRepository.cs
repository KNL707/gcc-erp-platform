using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerCustomerRepository(SalesDbContext db) : ICustomerRepository
{
    public async Task<Customer?> FindByIdAsync(
        CustomerId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.Customers
            .Include(c => c.Contacts)
            .Include(c => c.Addresses)
            .FirstOrDefaultAsync(
                c => EF.Property<CustomerId>(c, "Id") == id
                  && EF.Property<TenantId>(c, "TenantId") == tenantId, ct);
    }

    public async Task<Customer?> FindBySourceCrmAccountIdAsync(
        Guid sourceCrmAccountId, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.Customers
            .Include(c => c.Contacts)
            .Include(c => c.Addresses)
            .FirstOrDefaultAsync(
                c => c.SourceCrmAccountId == sourceCrmAccountId
                  && EF.Property<TenantId>(c, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<Customer>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.Customers
            .Include(c => c.Contacts)
            .Include(c => c.Addresses)
            .Where(c => c.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(c, "TenantId") == tenantId)
            .OrderBy(c => c.LegalName)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task<IReadOnlyList<Customer>> FindByParentCustomerIdAsync(
        Guid parentCustomerId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.Customers
            .Where(c => c.ParentCustomerId == parentCustomerId
                     && EF.Property<TenantId>(c, "TenantId") == tenantId)
            .OrderBy(c => c.LegalName)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(Customer customer, CancellationToken ct = default)
    {
        await db.Customers.AddAsync(customer, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Customer customer, CancellationToken ct = default)
    {
        db.Customers.Update(customer);
        await db.SaveChangesAsync(ct);
    }
}
