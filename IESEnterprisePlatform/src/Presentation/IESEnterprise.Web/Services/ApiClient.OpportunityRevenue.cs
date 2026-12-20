namespace IESEnterprise.Web.Services;

// SLS-19a/19b — Opportunity revenue + competitors

public sealed partial class ApiClient
{
    public Task<OpportunityRevenueBundleDto?> GetOpportunityRevenueAsync(
        Guid opportunityId, CancellationToken ct = default) =>
        GetAsync<OpportunityRevenueBundleDto>(
            $"/api/crm/opportunities/{opportunityId}/revenue", ct);

    public Task<Guid> AddOpportunityLineAsync(
        Guid opportunityId, AddOpportunityLineRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddOpportunityLineRequest, Guid>(
            $"/api/crm/opportunities/{opportunityId}/lines", request, ct);

    public Task SetOpportunityRevenueSplitsAsync(
        Guid opportunityId, SetRevenueSplitsRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{opportunityId}/revenue-splits", request, ct);

    public Task<Guid> AddOpportunityRevenueScheduleAsync(
        Guid opportunityId, AddRevenueScheduleRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddRevenueScheduleRequest, Guid>(
            $"/api/crm/opportunities/{opportunityId}/revenue-schedule", request, ct);

    public Task<IReadOnlyList<CompetitorListItemDto>?> ListCompetitorsAsync(
        Guid businessUnitId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CompetitorListItemDto>>(
            $"/api/crm/competitors?businessUnitId={businessUnitId}", ct);

    public Task<Guid> CreateCompetitorAsync(
        CreateCompetitorRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateCompetitorRequest, Guid>("/api/crm/competitors", request, ct);

    public Task<IReadOnlyList<OpportunityCompetitorItemDto>?> ListOpportunityCompetitorsAsync(
        Guid opportunityId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<OpportunityCompetitorItemDto>>(
            $"/api/crm/opportunities/{opportunityId}/competitors", ct);

    public Task<Guid> LinkOpportunityCompetitorAsync(
        Guid opportunityId, LinkOpportunityCompetitorRequest request, CancellationToken ct = default) =>
        PostStructAsync<LinkOpportunityCompetitorRequest, Guid>(
            $"/api/crm/opportunities/{opportunityId}/competitors", request, ct);

    public Task UnlinkOpportunityCompetitorAsync(
        Guid opportunityId, Guid linkId, CancellationToken ct = default) =>
        DeleteAsync($"/api/crm/opportunities/{opportunityId}/competitors/{linkId}", ct);
}

public sealed record OpportunityRevenueBundleDto(
    Guid OpportunityId,
    IReadOnlyList<OpportunityLineItemDto> Lines,
    IReadOnlyList<OpportunitySplitItemDto> Splits,
    IReadOnlyList<OpportunityScheduleItemDto> Schedule);

public sealed record OpportunityLineItemDto(
    Guid LineId, string Description, decimal Quantity, decimal UnitPrice,
    decimal LineTotal, string CurrencyCode, Guid? ProductId, int SortOrder);

public sealed record OpportunitySplitItemDto(
    Guid SplitId, Guid UserId, string? UserDisplayName, decimal PercentShare);

public sealed record OpportunityScheduleItemDto(
    Guid EntryId, DateOnly ScheduleDate, decimal Amount, string CurrencyCode,
    Guid? OpportunityLineId, string? Notes);

public sealed record AddOpportunityLineRequest(
    Guid TenantId, Guid BusinessUnitId, Guid OpportunityId,
    string Description, decimal Quantity, decimal UnitPrice, string CurrencyCode,
    Guid? ProductId = null, int SortOrder = 0);

public sealed record SetRevenueSplitsRequest(
    Guid TenantId, Guid BusinessUnitId, Guid OpportunityId,
    IReadOnlyList<RevenueSplitItemRequest> Splits);

public sealed record RevenueSplitItemRequest(
    Guid UserId, decimal PercentShare, string? UserDisplayName = null);

public sealed record AddRevenueScheduleRequest(
    Guid TenantId, Guid BusinessUnitId, Guid OpportunityId,
    DateOnly ScheduleDate, decimal Amount, string CurrencyCode,
    Guid? OpportunityLineId = null, string? Notes = null);

public sealed record CompetitorListItemDto(
    Guid CompetitorId, string Name, string? Website, string? Notes, bool IsActive);

public sealed record CreateCompetitorRequest(
    Guid TenantId, Guid BusinessUnitId, string Name,
    string? Website = null, string? Notes = null);

public sealed record OpportunityCompetitorItemDto(
    Guid LinkId, Guid CompetitorId, string CompetitorName,
    string Strength, string Outcome, string? Notes);

public sealed record LinkOpportunityCompetitorRequest(
    Guid TenantId, Guid BusinessUnitId, Guid OpportunityId, Guid CompetitorId,
    string Strength = "Unknown", string Outcome = "Open", string? Notes = null);
