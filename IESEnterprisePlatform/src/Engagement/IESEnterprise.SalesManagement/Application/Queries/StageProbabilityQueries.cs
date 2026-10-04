using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

// ── FC-3 List stage probabilities (resolved view for admin) ──────────────────

public sealed record StageProbabilityDto(
    string Stage,
    decimal ProbabilityPercent,
    bool IsApproved,
    string Source, // "BU" | "Tenant" | "Seed"
    Guid? BusinessUnitId);

[Permission("Forecast:Configure")]
public sealed record ListStageProbabilitiesQuery(
    Guid TenantId,
    Guid? BusinessUnitId = null) : IQuery<IReadOnlyList<StageProbabilityDto>>;

internal sealed class ListStageProbabilitiesQueryHandler(
    SalesDbContext db) : IRequestHandler<ListStageProbabilitiesQuery, IReadOnlyList<StageProbabilityDto>>
{
    public async Task<IReadOnlyList<StageProbabilityDto>> Handle(
        ListStageProbabilitiesQuery query, CancellationToken ct)
    {
        var tenantId = query.TenantId;
        var buId = query.BusinessUnitId;

        var rows = await db.Database
            .SqlQuery<StageProbRawRow>($"""
                SELECT Stage, ProbabilityPercent, IsApproved, BusinessUnitId
                FROM [sales].[StageProbabilityConfigs]
                WHERE TenantId = {tenantId}
                  AND (BusinessUnitId IS NULL OR BusinessUnitId = {buId})
                """)
            .ToListAsync(ct);

        var result = new List<StageProbabilityDto>();
        foreach (var stage in StageProbabilityConfig.ConfigurableStages)
        {
            var buRow = buId is Guid g
                ? rows.FirstOrDefault(r => r.Stage == stage && r.BusinessUnitId == g)
                : null;
            if (buRow is not null)
            {
                result.Add(new StageProbabilityDto(
                    stage, buRow.ProbabilityPercent, buRow.IsApproved, "BU", buRow.BusinessUnitId));
                continue;
            }

            var tenantRow = rows.FirstOrDefault(r => r.Stage == stage && r.BusinessUnitId is null);
            if (tenantRow is not null)
            {
                result.Add(new StageProbabilityDto(
                    stage, tenantRow.ProbabilityPercent, tenantRow.IsApproved, "Tenant", null));
                continue;
            }

            var seed = StageProbabilityConfig.BuiltInSeed[stage];
            result.Add(new StageProbabilityDto(stage, seed, IsApproved: false, "Seed", null));
        }

        return result.AsReadOnly();
    }

    private sealed class StageProbRawRow
    {
        public string Stage { get; set; } = null!;
        public decimal ProbabilityPercent { get; set; }
        public bool IsApproved { get; set; }
        public Guid? BusinessUnitId { get; set; }
    }
}
