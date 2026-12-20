namespace IESEnterprise.Web.Services;

public sealed partial class ApiClient
{
    public Task<OpportunityStageAdvisorDto?> GetOpportunityStageAdvisorAsync(
        Guid opportunityId, CancellationToken ct = default) =>
        GetAsync<OpportunityStageAdvisorDto>(
            $"/api/crm/opportunities/{opportunityId}/stage-advisor", ct);
}

public sealed record StageChecklistItemClientDto(
    string Code, string Label, bool RequiredForAdvance, bool Completed);

public sealed record OpportunityStageAdvisorDto(
    Guid OpportunityId,
    string Status,
    DateTimeOffset StageEnteredAt,
    int DaysInCurrentStage,
    IReadOnlyList<StageChecklistItemClientDto> Checklist,
    bool RequiredChecklistComplete,
    int? HealthScore,
    string HealthBand,
    IReadOnlyList<string> HealthFactors);
