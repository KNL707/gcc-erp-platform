using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

public sealed record StageChecklistItemDto(
    string Code,
    string Label,
    bool RequiredForAdvance,
    bool Completed);

public sealed record OpportunityStageAdvisorDto(
    Guid OpportunityId,
    string Status,
    DateTimeOffset StageEnteredAt,
    int DaysInCurrentStage,
    IReadOnlyList<StageChecklistItemDto> Checklist,
    bool RequiredChecklistComplete,
    int? HealthScore,
    string HealthBand,
    IReadOnlyList<string> HealthFactors);

[Permission("Opportunity:Read")]
public sealed record GetOpportunityStageAdvisorQuery(Guid TenantId, Guid OpportunityId)
    : IRequest<OpportunityStageAdvisorDto?>;

internal sealed class GetOpportunityStageAdvisorHandler(CrmDbContext db)
    : IRequestHandler<GetOpportunityStageAdvisorQuery, OpportunityStageAdvisorDto?>
{
    public async Task<OpportunityStageAdvisorDto?> Handle(
        GetOpportunityStageAdvisorQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var oppId = new OpportunityId(query.OpportunityId);

        var opp = await db.Opportunities.AsNoTracking().FirstOrDefaultAsync(
            o => EF.Property<OpportunityId>(o, "Id") == oppId
              && EF.Property<TenantId>(o, "TenantId") == tenantId, ct);
        if (opp is null) return null;

        var asOf = DateTimeOffset.UtcNow;
        var stageEntered = opp.StageEnteredAt == default ? opp.CreatedAt : opp.StageEnteredAt;
        var daysInStage = Math.Max(0, (int)(asOf - stageEntered).TotalDays);

        var defs = StageActivityChecklist.ForStage(opp.Status.ToString());
        var checklist = defs.Select(d => new StageChecklistItemDto(
            d.Code, d.Label, d.RequiredForAdvance, Completed: false)).ToList();

        var requiredComplete = checklist.Count(c => c.RequiredForAdvance) == 0
            || checklist.Where(c => c.RequiredForAdvance).All(c => c.Completed);

        var health = OpportunityHealthScorer.Score(
            new OpportunityHealthInput(
                Status: opp.Status,
                DaysInCurrentStage: daysInStage,
                ExpectedCloseDate: opp.ExpectedCloseDate,
                EstimatedValue: opp.EstimatedValue,
                HasOwner: opp.AssignedToUserId is not null,
                DaysSinceLastActivity: null,
                OverdueOpenTasks: 0),
            asOf);

        return new OpportunityStageAdvisorDto(
            opp.Id.Value,
            opp.Status.ToString(),
            stageEntered,
            daysInStage,
            checklist,
            requiredComplete,
            health.Score,
            health.Band.ToString(),
            health.Factors.Select(f => f.Message).ToList());
    }
}
