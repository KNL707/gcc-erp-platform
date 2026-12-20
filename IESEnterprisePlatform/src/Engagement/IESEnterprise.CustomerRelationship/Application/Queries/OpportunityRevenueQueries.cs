using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

public sealed record OpportunityLineDto(
    Guid LineId,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    string CurrencyCode,
    Guid? ProductId,
    int SortOrder);

public sealed record OpportunityRevenueSplitDto(
    Guid SplitId,
    Guid UserId,
    string? UserDisplayName,
    decimal PercentShare);

public sealed record OpportunityRevenueScheduleDto(
    Guid EntryId,
    DateOnly ScheduleDate,
    decimal Amount,
    string CurrencyCode,
    Guid? OpportunityLineId,
    string? Notes);

public sealed record OpportunityRevenueBundleDto(
    Guid OpportunityId,
    IReadOnlyList<OpportunityLineDto> Lines,
    IReadOnlyList<OpportunityRevenueSplitDto> Splits,
    IReadOnlyList<OpportunityRevenueScheduleDto> Schedule);

[Permission("Opportunity:Read")]
public sealed record GetOpportunityRevenueQuery(Guid TenantId, Guid OpportunityId)
    : IRequest<OpportunityRevenueBundleDto?>;

/// <summary>
/// SLS-19a — raw SQL load of lines + splits + schedule (Rules 5.33–5.37).
/// </summary>
internal sealed class GetOpportunityRevenueHandler(CrmDbContext db)
    : IRequestHandler<GetOpportunityRevenueQuery, OpportunityRevenueBundleDto?>
{
    public async Task<OpportunityRevenueBundleDto?> Handle(GetOpportunityRevenueQuery query, CancellationToken ct)
    {
        var tenantParam = new SqlParameter("@tenantId", query.TenantId);
        var oppParam = new SqlParameter("@opportunityId", query.OpportunityId);

        var exists = await db.Database.SqlQueryRaw<Guid>(
            """
            SELECT OpportunityId AS Value
            FROM crm.Opportunities
            WHERE TenantId = @tenantId AND OpportunityId = @opportunityId
            """, tenantParam, oppParam).FirstOrDefaultAsync(ct);
        if (exists == Guid.Empty)
            return null;

        var lines = await db.Database.SqlQueryRaw<OpportunityLineRow>(
            """
            SELECT Id AS LineId, Description, Quantity, UnitPrice,
                   (Quantity * UnitPrice) AS LineTotal, CurrencyCode, ProductId, SortOrder
            FROM crm.OpportunityLines
            WHERE TenantId = @tenantId AND OpportunityId = @opportunityId
            ORDER BY SortOrder, Description
            """, tenantParam, oppParam).ToListAsync(ct);

        var splits = await db.Database.SqlQueryRaw<OpportunitySplitRow>(
            """
            SELECT Id AS SplitId, UserId, UserDisplayName, PercentShare
            FROM crm.OpportunityRevenueSplits
            WHERE TenantId = @tenantId AND OpportunityId = @opportunityId
            ORDER BY PercentShare DESC
            """, tenantParam, oppParam).ToListAsync(ct);

        var schedule = await db.Database.SqlQueryRaw<OpportunityScheduleRow>(
            """
            SELECT Id AS EntryId, ScheduleDate, Amount, CurrencyCode, OpportunityLineId, Notes
            FROM crm.OpportunityRevenueSchedule
            WHERE TenantId = @tenantId AND OpportunityId = @opportunityId
            ORDER BY ScheduleDate
            """, tenantParam, oppParam).ToListAsync(ct);

        return new OpportunityRevenueBundleDto(
            query.OpportunityId,
            lines.Select(l => new OpportunityLineDto(
                l.LineId, l.Description, l.Quantity, l.UnitPrice, l.LineTotal,
                l.CurrencyCode, l.ProductId, l.SortOrder)).ToList(),
            splits.Select(s => new OpportunityRevenueSplitDto(
                s.SplitId, s.UserId, s.UserDisplayName, s.PercentShare)).ToList(),
            schedule.Select(s => new OpportunityRevenueScheduleDto(
                s.EntryId, s.ScheduleDate, s.Amount, s.CurrencyCode,
                s.OpportunityLineId, s.Notes)).ToList());
    }

    public sealed class OpportunityLineRow
    {
        public Guid LineId { get; set; }
        public string Description { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
        public string CurrencyCode { get; set; } = "";
        public Guid? ProductId { get; set; }
        public int SortOrder { get; set; }
    }

    public sealed class OpportunitySplitRow
    {
        public Guid SplitId { get; set; }
        public Guid UserId { get; set; }
        public string? UserDisplayName { get; set; }
        public decimal PercentShare { get; set; }
    }

    public sealed class OpportunityScheduleRow
    {
        public Guid EntryId { get; set; }
        public DateOnly ScheduleDate { get; set; }
        public decimal Amount { get; set; }
        public string CurrencyCode { get; set; } = "";
        public Guid? OpportunityLineId { get; set; }
        public string? Notes { get; set; }
    }
}
