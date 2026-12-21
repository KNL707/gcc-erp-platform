using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

/// <summary>
/// SLS-27 — deterministic opportunity health (rule 5.47). Activity signals are
/// optional because CRM must not take a project reference on ActivityLog;
/// callers (API composition / MCP) may supply them from the activity timeline.
/// </summary>
[Permission("Opportunity:Read")]
public sealed record GetOpportunityHealthQuery(
    Guid TenantId,
    Guid OpportunityId,
    int? DaysSinceLastActivity = null,
    int OverdueOpenTasks = 0) : IRequest<OpportunityHealthDto?>;

public sealed record OpportunityHealthFactorDto(string Code, int Points, string Message);

public sealed record OpportunityHealthDto(
    Guid OpportunityId,
    int? Score,
    string Band,
    string Status,
    int DaysInCurrentStage,
    IReadOnlyList<OpportunityHealthFactorDto> Factors);

internal sealed class GetOpportunityHealthHandler(
    IOpportunityRepository opportunityRepository)
    : IRequestHandler<GetOpportunityHealthQuery, OpportunityHealthDto?>
{
    public async Task<OpportunityHealthDto?> Handle(GetOpportunityHealthQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var opportunity = await opportunityRepository.FindByIdAsync(
            new OpportunityId(query.OpportunityId), tenantId, ct);

        if (opportunity is null)
            return null;

        var result = ScoreOpportunity(opportunity, query.DaysSinceLastActivity, query.OverdueOpenTasks, out var daysInStage);

        return new OpportunityHealthDto(
            opportunity.Id.Value,
            result.Score,
            result.Band.ToString(),
            opportunity.Status.ToString(),
            daysInStage,
            result.Factors.Select(f => new OpportunityHealthFactorDto(f.Code, f.Points, f.Message)).ToList());
    }

    internal static OpportunityHealthResult ScoreOpportunity(
        Domain.Aggregates.Opportunity opportunity,
        int? daysSinceLastActivity,
        int overdueOpenTasks,
        out int daysInStage)
    {
        var asOf = DateTimeOffset.UtcNow;
        daysInStage = Math.Max(0, (int)(asOf - opportunity.StageEnteredAt).TotalDays);

        var input = new OpportunityHealthInput(
            opportunity.Status,
            daysInStage,
            opportunity.ExpectedCloseDate,
            opportunity.EstimatedValue,
            HasOwner: opportunity.AssignedToUserId.HasValue,
            DaysSinceLastActivity: daysSinceLastActivity,
            OverdueOpenTasks: Math.Max(0, overdueOpenTasks));

        return OpportunityHealthScorer.Score(input, asOf);
    }
}

[Permission("Opportunity:Read")]
public sealed record GetOpportunityNextBestActionQuery(
    Guid TenantId,
    Guid OpportunityId,
    int? DaysSinceLastActivity = null,
    int OverdueOpenTasks = 0) : IRequest<NextBestActionDto?>;

public sealed record NextBestActionDto(
    Guid OpportunityId,
    int? HealthScore,
    string Band,
    string PrimaryActionCode,
    string PrimaryAction,
    IReadOnlyList<string> SupportingActions,
    IReadOnlyList<OpportunityHealthFactorDto> Factors);

internal sealed class GetOpportunityNextBestActionHandler(
    IOpportunityRepository opportunityRepository)
    : IRequestHandler<GetOpportunityNextBestActionQuery, NextBestActionDto?>
{
    public async Task<NextBestActionDto?> Handle(GetOpportunityNextBestActionQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var opportunity = await opportunityRepository.FindByIdAsync(
            new OpportunityId(query.OpportunityId), tenantId, ct);

        if (opportunity is null)
            return null;

        var health = GetOpportunityHealthHandler.ScoreOpportunity(
            opportunity, query.DaysSinceLastActivity, query.OverdueOpenTasks, out _);

        var factors = health.Factors
            .Select(f => new OpportunityHealthFactorDto(f.Code, f.Points, f.Message))
            .ToList();

        var nba = NextBestActionAdvisor.FromHealth(
            opportunity.Id.Value,
            health.Score,
            health.Band.ToString(),
            health.Factors);

        return new NextBestActionDto(
            nba.OpportunityId,
            nba.HealthScore,
            nba.Band,
            nba.PrimaryActionCode,
            nba.PrimaryAction,
            nba.SupportingActions,
            factors);
    }
}
