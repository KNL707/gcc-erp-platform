using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Ports;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>CM-7 Phase-1: self + direct PaysFor dependents (one hop).</summary>
public sealed class CreditFamilyService(ICustomerRelationshipRepository relationships) : ICreditFamilyService
{
    public async Task<IReadOnlyList<CustomerId>> GetFamilyMemberIdsAsync(
        TenantId tenantId,
        CustomerId customerId,
        DateOnly? asOf = null,
        CancellationToken ct = default)
    {
        var day = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var paysFor = await relationships.ListActivePaysForFromAsync(tenantId, customerId, day, ct);
        var members = new List<CustomerId> { customerId };
        foreach (var r in paysFor)
        {
            if (members.All(m => m.Value != r.ToCustomerId.Value))
                members.Add(r.ToCustomerId);
        }
        return members;
    }

    public async Task<CustomerId?> FindPayerAsync(
        TenantId tenantId,
        CustomerId customerId,
        DateOnly? asOf = null,
        CancellationToken ct = default)
    {
        var day = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var rel = await relationships.FindActivePayerForAsync(tenantId, customerId, day, ct);
        return rel?.FromCustomerId;
    }
}
