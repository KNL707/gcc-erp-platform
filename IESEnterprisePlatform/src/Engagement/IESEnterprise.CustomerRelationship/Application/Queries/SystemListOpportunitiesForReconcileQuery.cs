using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

/// <summary>
/// FC-2 — CRM-side primitives for Sales pipeline reconcile (no domain types cross the boundary).
/// Sales sends this via MediatR; handler lives only in CRM.
/// </summary>
public sealed record SystemListOpportunitiesForReconcileQuery(
    Guid TenantId,
    Guid? BusinessUnitId) : IRequest<IReadOnlyList<CrmOpportunityReconcileRow>>;

public sealed record CrmOpportunityReconcileRow(
    Guid OpportunityId,
    Guid AccountId,
    Guid BusinessUnitId,
    string Title,
    string AccountName,
    string Status,
    decimal EstimatedValue,
    string? Currency,
    DateTimeOffset? ExpectedCloseDate,
    Guid? AssignedToUserId,
    string? AssignedToName,
    DateTimeOffset? ClosedAt,
    decimal? ValueAtClose,
    string? CurrencyAtClose);

internal sealed class SystemListOpportunitiesForReconcileQueryHandler(CrmDbContext db)
    : IRequestHandler<SystemListOpportunitiesForReconcileQuery, IReadOnlyList<CrmOpportunityReconcileRow>>
{
    public async Task<IReadOnlyList<CrmOpportunityReconcileRow>> Handle(
        SystemListOpportunitiesForReconcileQuery query, CancellationToken ct)
    {
        var tenantId = query.TenantId;
        var bu = query.BusinessUnitId;

        // Variable-first SQL (rules 5.33 / 5.37). Account name via LEFT JOIN in CRM schema only.
        var rows = await db.Database
            .SqlQuery<RawRow>($"""
                SELECT
                    o.Id                AS OpportunityId,
                    o.AccountId,
                    o.BusinessUnitId,
                    o.Title,
                    ISNULL(a.Name, CAST(o.AccountId AS nvarchar(36))) AS AccountName,
                    CAST(o.Status AS nvarchar(50)) AS Status,
                    ISNULL(o.EstimatedValue, 0) AS EstimatedValue,
                    o.Currency,
                    o.ExpectedCloseDate,
                    o.AssignedToUserId,
                    o.AssignedToUserName AS AssignedToName,
                    o.ClosedAt,
                    o.EstimatedValue AS ValueAtClose,
                    o.Currency AS CurrencyAtClose
                FROM Opportunities o
                LEFT JOIN Accounts a ON a.Id = o.AccountId AND a.TenantId = o.TenantId
                WHERE o.TenantId = {tenantId}
                  AND ({bu} IS NULL OR o.BusinessUnitId = {bu})
                """)
            .ToListAsync(ct);

        return rows
            .Select(r => new CrmOpportunityReconcileRow(
                r.OpportunityId,
                r.AccountId,
                r.BusinessUnitId,
                r.Title ?? string.Empty,
                r.AccountName ?? string.Empty,
                r.Status ?? string.Empty,
                r.EstimatedValue,
                r.Currency,
                r.ExpectedCloseDate,
                r.AssignedToUserId,
                r.AssignedToName,
                r.ClosedAt,
                r.ValueAtClose,
                r.CurrencyAtClose))
            .ToList()
            .AsReadOnly();
    }

    private sealed class RawRow
    {
        public Guid OpportunityId { get; set; }
        public Guid AccountId { get; set; }
        public Guid BusinessUnitId { get; set; }
        public string? Title { get; set; }
        public string? AccountName { get; set; }
        public string? Status { get; set; }
        public decimal EstimatedValue { get; set; }
        public string? Currency { get; set; }
        public DateTimeOffset? ExpectedCloseDate { get; set; }
        public Guid? AssignedToUserId { get; set; }
        public string? AssignedToName { get; set; }
        public DateTimeOffset? ClosedAt { get; set; }
        public decimal? ValueAtClose { get; set; }
        public string? CurrencyAtClose { get; set; }
    }
}
