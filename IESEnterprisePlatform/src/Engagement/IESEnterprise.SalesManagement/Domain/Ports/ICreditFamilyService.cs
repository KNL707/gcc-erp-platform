using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Ports;

public interface ICreditFamilyService
{
    Task<IReadOnlyList<CustomerId>> GetFamilyMemberIdsAsync(
        TenantId tenantId,
        CustomerId customerId,
        DateOnly? asOf = null,
        CancellationToken ct = default);

    Task<CustomerId?> FindPayerAsync(
        TenantId tenantId,
        CustomerId customerId,
        DateOnly? asOf = null,
        CancellationToken ct = default);
}

public sealed record CreditFamilyExposureSnapshot(
    Guid HeadCustomerId,
    IReadOnlyList<Guid> MemberCustomerIds,
    decimal FamilyConfirmedNotInvoicedTotal,
    string CurrencyCode,
    decimal? ArBalanceTotal,
    bool ArIncluded,
    string Disclaimer);
