using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Queries;

[Permission("Customer:Read")]
public sealed record GetCreditFamilyExposureQuery(
    Guid TenantId,
    Guid CustomerId,
    string? PreferredCurrency) : IRequest<CreditFamilyExposureSnapshot>;

public sealed class GetCreditFamilyExposureHandler(
    ICreditFamilyService family,
    ICreditExposurePort exposure) : IRequestHandler<GetCreditFamilyExposureQuery, CreditFamilyExposureSnapshot>
{
    public async Task<CreditFamilyExposureSnapshot> Handle(
        GetCreditFamilyExposureQuery request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var headId = new CustomerId(request.CustomerId);
        var members = await family.GetFamilyMemberIdsAsync(tenantId, headId, ct: ct);

        decimal total = 0m;
        string currency = request.PreferredCurrency?.Trim().ToUpperInvariant() ?? "AED";
        string disclaimer = NullArCreditExposureContribution.Disclaimer
            + " Family exposure includes self and active PaysFor dependents (one hop).";

        foreach (var member in members)
        {
            var snap = await exposure.GetExposureAsync(tenantId, member, currency, ct);
            total += snap.ConfirmedNotInvoicedTotal;
            currency = snap.CurrencyCode;
        }

        return new CreditFamilyExposureSnapshot(
            headId.Value,
            members.Select(m => m.Value).ToList(),
            total,
            currency,
            NullArCreditExposureContribution.Balance,
            NullArCreditExposureContribution.Included,
            disclaimer);
    }
}
