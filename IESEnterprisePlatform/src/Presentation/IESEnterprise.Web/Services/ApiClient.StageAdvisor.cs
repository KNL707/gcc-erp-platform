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
