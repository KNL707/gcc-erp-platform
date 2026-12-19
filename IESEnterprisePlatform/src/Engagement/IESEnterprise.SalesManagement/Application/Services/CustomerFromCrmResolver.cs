using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>
/// SLS-15B-2 — find-or-create Sales Customer from CRM Account id (filtered unique SourceCrmAccountId).
/// </summary>
public sealed class CustomerFromCrmResolver(
    ICustomerRepository customerRepository,
    CustomerNumberAllocator numberAllocator)
{
    public async Task<Guid?> ResolveOrCreateAsync(
        Guid tenantIdValue,
        Guid businessUnitId,
        Guid? sourceCrmAccountId,
        string? legalNameHint,
        CancellationToken ct)
    {
        if (sourceCrmAccountId is null || sourceCrmAccountId == Guid.Empty)
            return null;

        var tenantId = new TenantId(tenantIdValue);
        var existing = await customerRepository.FindBySourceCrmAccountIdAsync(
            sourceCrmAccountId.Value, tenantId, ct);
        if (existing is not null)
            return existing.Id.Value;

        var number = await numberAllocator.AllocateAsync(
            tenantIdValue,
            businessUnitId,
            explicitNumber: null,
            fallbackKey: sourceCrmAccountId.Value.ToString("N")[..8],
            ct);

        var legalName = string.IsNullOrWhiteSpace(legalNameHint)
            ? $"CRM Account {sourceCrmAccountId.Value}"
            : legalNameHint.Trim();

        var customer = Customer.CreateFromCrmAccount(
            tenantId,
            businessUnitId,
            number,
            sourceCrmAccountId.Value,
            legalName);

        await customerRepository.AddAsync(customer, ct);
        return customer.Id.Value;
    }
}
