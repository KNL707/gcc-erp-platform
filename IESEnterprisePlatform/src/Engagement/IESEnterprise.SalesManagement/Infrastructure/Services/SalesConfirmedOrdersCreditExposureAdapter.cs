using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Services;

/// <summary>CM-5 Phase-1 exposure = confirmed order totals. No AR.</summary>
public sealed class SalesConfirmedOrdersCreditExposureAdapter(SalesDbContext db) : ICreditExposurePort
{
    public async Task<CreditExposureSnapshot> GetExposureAsync(
        TenantId tenantId,
        CustomerId customerId,
        string? preferredCurrency,
        CancellationToken ct = default)
    {
        var currency = preferredCurrency?.Trim().ToUpperInvariant() ?? "AED";

        var total = await db.SalesOrders.AsNoTracking()
            .Where(o => EF.Property<Guid>(o, "TenantId") == tenantId.Value
                     && EF.Property<Guid?>(o, "CustomerId") == customerId.Value
                     && EF.Property<string>(o, "Status") == "Confirmed")
            .SumAsync(o => (decimal?)EF.Property<decimal>(o, "GrandTotal"), ct) ?? 0m;

        return new CreditExposureSnapshot(
            customerId.Value,
            total,
            currency,
            NullArCreditExposureContribution.Balance,
            NullArCreditExposureContribution.Included,
            NullArCreditExposureContribution.Disclaimer);
    }
}
