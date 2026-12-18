using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

/// <summary>
/// SalesOrder / commission persistence.
/// Rule 5.22: never compare value-object keys as Guid via EF.Property&lt;Guid&gt; — that
/// triggers EF Core ValueConverter.Sanitize IConvertible failures on TenantId/Id.
/// Use EF.Property&lt;TenantId&gt; / EF.Property&lt;SalesOrderId&gt; (same pattern as Quote repo).
/// </summary>
public sealed class SqlServerSalesOrderRepository(
    SalesDbContext db,
    IOutboxDispatcher dispatcher) : ISalesOrderRepository
{
    public async Task<SalesOrder?> FindByIdAsync(SalesOrderId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.SalesOrders.FirstOrDefaultAsync(
            o => EF.Property<SalesOrderId>(o, "Id") == id
              && EF.Property<TenantId>(o, "TenantId") == tenantId, ct);

    public async Task<SalesOrder?> FindBySourceQuoteIdAsync(Guid quoteId, TenantId tenantId, CancellationToken ct = default) =>
        await db.SalesOrders.FirstOrDefaultAsync(
            o => o.SourceQuoteId == quoteId
              && EF.Property<TenantId>(o, "TenantId") == tenantId, ct);

    public async Task<IReadOnlyList<SalesOrder>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.SalesOrders
            .Where(o => o.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(o, "TenantId") == tenantId)
            .ToListAsync(ct);

    /// <summary>Tracks the order without saving — caller commits atomically with the quote.</summary>
    public void Stage(SalesOrder order) => db.SalesOrders.Add(order);

    public async Task AddAsync(SalesOrder order, CancellationToken ct = default)
    {
        db.SalesOrders.Add(order);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(order.DomainEvents, ct);
        order.ClearDomainEvents();
    }

    public async Task UpdateAsync(SalesOrder order, CancellationToken ct = default)
    {
        db.SalesOrders.Update(order);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(order.DomainEvents, ct);
        order.ClearDomainEvents();
    }
}

public sealed class SqlServerCommissionPlanRepository(SalesDbContext db) : ICommissionPlanRepository
{
    public async Task<CommissionPlan?> FindByIdAsync(CommissionPlanId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.CommissionPlans
            .FirstOrDefaultAsync(
                p => EF.Property<CommissionPlanId>(p, "Id") == id
                  && EF.Property<TenantId>(p, "TenantId") == tenantId,
                ct);

    public async Task<CommissionPlan?> FindActiveForBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, DateOnly asOf, CancellationToken ct = default) =>
        await db.CommissionPlans
            .Where(p =>
                EF.Property<TenantId>(p, "TenantId") == tenantId &&
                p.IsActive &&
                p.EffectiveFrom <= asOf &&
                (p.EffectiveTo == null || p.EffectiveTo >= asOf) &&
                (p.BusinessUnitId == null || p.BusinessUnitId == businessUnitId))
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync(ct);

    public async Task AddAsync(CommissionPlan plan, CancellationToken ct = default)
    {
        db.CommissionPlans.Add(plan);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(CommissionPlan plan, CancellationToken ct = default)
    {
        db.CommissionPlans.Update(plan);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerCommissionRecordRepository(SalesDbContext db) : ICommissionRecordRepository
{
    public async Task<CommissionRecord?> FindByIdAsync(CommissionRecordId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.CommissionRecords
            .FirstOrDefaultAsync(
                r => EF.Property<CommissionRecordId>(r, "Id") == id
                  && EF.Property<TenantId>(r, "TenantId") == tenantId,
                ct);

    public async Task<IReadOnlyList<CommissionRecord>> FindBySalesOrderAsync(
        Guid salesOrderId, TenantId tenantId, CancellationToken ct = default) =>
        await db.CommissionRecords
            .Where(r => r.SalesOrderId == salesOrderId
                     && EF.Property<TenantId>(r, "TenantId") == tenantId)
            .ToListAsync(ct);

    public async Task AddAsync(CommissionRecord record, CancellationToken ct = default)
    {
        db.CommissionRecords.Add(record);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(CommissionRecord record, CancellationToken ct = default)
    {
        db.CommissionRecords.Update(record);
        await db.SaveChangesAsync(ct);
    }
}
