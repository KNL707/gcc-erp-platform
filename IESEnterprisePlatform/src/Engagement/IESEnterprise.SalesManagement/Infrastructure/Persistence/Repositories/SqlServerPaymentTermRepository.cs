using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerPaymentTermRepository(SalesDbContext db) : IPaymentTermRepository
{
    public async Task AddAsync(PaymentTerm term, CancellationToken ct = default)
    {
        await db.PaymentTerms.AddAsync(term, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(PaymentTerm term, CancellationToken ct = default)
    {
        db.PaymentTerms.Update(term);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PaymentTerm?> FindByIdAsync(Guid id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.PaymentTerms
            .FirstOrDefaultAsync(
                t => t.Id == new PaymentTermId(id)
                  && EF.Property<TenantId>(t, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<PaymentTerm>> ListByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.PaymentTerms
            .Where(t => EF.Property<TenantId>(t, "TenantId") == tenantId)
            .OrderBy(t => t.Code)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }
}
