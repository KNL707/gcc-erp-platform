using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using CustomerRelationshipEntity = IESEnterprise.SalesManagement.Domain.Entities.CustomerRelationship;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerCustomerRelationshipRepository(SalesDbContext db)
    : ICustomerRelationshipRepository
{
    public async Task AddAsync(CustomerRelationshipEntity row, CancellationToken ct = default)
    {
        await db.CustomerRelationships.AddAsync(row, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(CustomerRelationshipEntity row, CancellationToken ct = default)
    {
        db.CustomerRelationships.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<CustomerRelationshipEntity?> FindByIdAsync(
        Guid id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.CustomerRelationships
            .FirstOrDefaultAsync(
                r => r.Id == id
                  && EF.Property<TenantId>(r, "TenantId") == tenantId, ct);
    }

    public async Task<CustomerRelationshipEntity?> FindActiveAsync(
        TenantId tenantId, CustomerId from, CustomerId to, CustomerRelationshipKind kind, DateOnly asOf, CancellationToken ct = default)
    {
        return await db.CustomerRelationships
            .FirstOrDefaultAsync(
                r => EF.Property<TenantId>(r, "TenantId") == tenantId
                  && r.FromCustomerId == from
                  && r.ToCustomerId == to
                  && r.Kind == kind
                  && r.EffectiveFrom <= asOf
                  && (r.EffectiveTo == null || r.EffectiveTo >= asOf), ct);
    }

    public async Task<CustomerRelationshipEntity?> FindActivePayerForAsync(
        TenantId tenantId, CustomerId payee, DateOnly asOf, CancellationToken ct = default)
    {
        return await db.CustomerRelationships
            .FirstOrDefaultAsync(
                r => EF.Property<TenantId>(r, "TenantId") == tenantId
                  && r.ToCustomerId == payee
                  && r.Kind == CustomerRelationshipKind.PaysFor
                  && r.EffectiveFrom <= asOf
                  && (r.EffectiveTo == null || r.EffectiveTo >= asOf), ct);
    }

    public async Task<IReadOnlyList<CustomerRelationshipEntity>> ListByFromAsync(
        TenantId tenantId, CustomerId from, CancellationToken ct = default)
    {
        var results = await db.CustomerRelationships
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId
                     && r.FromCustomerId == from)
            .OrderByDescending(r => r.EffectiveFrom)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }

    public async Task<IReadOnlyList<CustomerRelationshipEntity>> ListInvolvingAsync(
        TenantId tenantId, CustomerId customerId, CancellationToken ct = default)
    {
        var results = await db.CustomerRelationships
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId
                     && (r.FromCustomerId == customerId || r.ToCustomerId == customerId))
            .OrderByDescending(r => r.EffectiveFrom)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }

    public async Task<IReadOnlyList<CustomerRelationshipEntity>> ListActivePaysForFromAsync(
        TenantId tenantId, CustomerId from, DateOnly asOf, CancellationToken ct = default)
    {
        var results = await db.CustomerRelationships
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId
                     && r.FromCustomerId == from
                     && r.Kind == CustomerRelationshipKind.PaysFor
                     && r.EffectiveFrom <= asOf
                     && (r.EffectiveTo == null || r.EffectiveTo >= asOf))
            .ToListAsync(ct);

        return results.AsReadOnly();
    }
}
