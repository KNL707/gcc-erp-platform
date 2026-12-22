using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Ports;

public interface ICreditExposurePort
{
    Task<CreditExposureSnapshot> GetExposureAsync(
        TenantId tenantId,
        CustomerId customerId,
        string? preferredCurrency,
        CancellationToken ct = default);
}

public sealed record CreditExposureSnapshot(
    Guid CustomerId,
    decimal ConfirmedNotInvoicedTotal,
    string CurrencyCode,
    decimal? ArBalanceTotal,
    bool ArIncluded,
    string Disclaimer);

public static class NullArCreditExposureContribution
{
    public static decimal? Balance => null;
    public static bool Included => false;
    public const string Disclaimer =
        "Exposure includes confirmed sales orders not yet invoiced only. AR balance is not included until Phase 2.";
}
