using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

public sealed record ContractExpiryAlertDto(
    Guid ContractId,
    string ContractNumber,
    Guid CustomerId,
    DateOnly? ExpiryDate,
    int DaysUntilExpiry,
    string Status);

[Permission("Contract:Read")]
public sealed record ListContractExpiryAlertsQuery(
    Guid TenantId,
    Guid? BusinessUnitId = null,
    int WithinDays = 90) : IRequest<IReadOnlyList<ContractExpiryAlertDto>>;

internal sealed class ListContractExpiryAlertsHandler(SalesDbContext db)
    : IRequestHandler<ListContractExpiryAlertsQuery, IReadOnlyList<ContractExpiryAlertDto>>
{
    public async Task<IReadOnlyList<ContractExpiryAlertDto>> Handle(
        ListContractExpiryAlertsQuery query, CancellationToken ct)
    {
        var tid = new TenantId(query.TenantId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var horizon = today.AddDays(query.WithinDays);

        var q = db.SalesContracts.AsNoTracking().Where(c =>
            EF.Property<TenantId>(c, "TenantId") == tid
            && c.Status == SalesContractStatus.Active
            && c.ExpiryDate != null
            && c.ExpiryDate <= horizon);

        if (query.BusinessUnitId is { } bu)
            q = q.Where(c => c.BusinessUnitId == bu);

        var rows = await q.OrderBy(c => c.ExpiryDate).ToListAsync(ct);
        return rows.Select(c =>
        {
            var days = c.ExpiryDate!.Value.DayNumber - today.DayNumber;
            return new ContractExpiryAlertDto(
                c.Id.Value, c.ContractNumber, c.CustomerId, c.ExpiryDate, days, c.Status.ToString());
        }).ToList();
    }
}
