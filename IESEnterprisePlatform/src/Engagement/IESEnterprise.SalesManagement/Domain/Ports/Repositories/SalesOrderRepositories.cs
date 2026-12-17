using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Ports.Repositories;

public interface ISalesOrderRepository
{
    Task<SalesOrder?> FindByIdAsync(SalesOrderId id, TenantId tenantId, CancellationToken ct = default);
    Task<SalesOrder?> FindBySourceQuoteIdAsync(Guid quoteId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<SalesOrder>> FindByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(SalesOrder order, CancellationToken ct = default);
    Task UpdateAsync(SalesOrder order, CancellationToken ct = default);
    void Stage(SalesOrder order);

}

public interface ICommissionPlanRepository
{
    Task<CommissionPlan?> FindByIdAsync(CommissionPlanId id, TenantId tenantId, CancellationToken ct = default);
    Task<CommissionPlan?> FindActiveForBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, DateOnly asOf, CancellationToken ct = default);
    Task AddAsync(CommissionPlan plan, CancellationToken ct = default);
    Task UpdateAsync(CommissionPlan plan, CancellationToken ct = default);
}

public interface ICommissionRecordRepository
{
    Task<CommissionRecord?> FindByIdAsync(CommissionRecordId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<CommissionRecord>> FindBySalesOrderAsync(Guid salesOrderId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(CommissionRecord record, CancellationToken ct = default);
    Task UpdateAsync(CommissionRecord record, CancellationToken ct = default);
}
