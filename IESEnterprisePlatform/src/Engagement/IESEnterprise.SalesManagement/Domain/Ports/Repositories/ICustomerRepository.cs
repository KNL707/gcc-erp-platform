using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Ports.Repositories;

public interface ICustomerRepository
{
    Task<Customer?> FindByIdAsync(CustomerId id, TenantId tenantId, CancellationToken ct = default);

    Task<Customer?> FindBySourceCrmAccountIdAsync(
        Guid sourceCrmAccountId, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<Customer>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    /// <summary>CM-12 — direct children for hierarchy tree.</summary>
    Task<IReadOnlyList<Customer>> FindByParentCustomerIdAsync(
        Guid parentCustomerId, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(Customer customer, CancellationToken ct = default);
    Task UpdateAsync(Customer customer, CancellationToken ct = default);
}
