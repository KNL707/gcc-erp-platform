namespace IESEnterprise.McpServer.Services;

/// <summary>
/// SLS-27 — scoring / NBA client methods. Requires McpApiClient to be `partial`.
/// </summary>
public sealed partial class McpApiClient
{
    public Task<OpportunityHealthMcpDto?> GetOpportunityHealthAsync(
        string bearerToken,
        string tenantSlug,
        Guid tenantId,
        Guid opportunityId,
        int? daysSinceLastActivity = null,
        int overdueOpenTasks = 0,
        CancellationToken ct = default)
    {
        var qs =
            $"tenantId={tenantId}" +
            (daysSinceLastActivity is { } d ? $"&daysSinceLastActivity={d}" : string.Empty) +
            $"&overdueOpenTasks={overdueOpenTasks}";

        return GetAsync<OpportunityHealthMcpDto>(
            bearerToken, tenantSlug,
            $"/api/crm/opportunities/{opportunityId}/health?{qs}",
            ct);
    }

    public Task<NextBestActionMcpDto?> GetOpportunityNextBestActionAsync(
        string bearerToken,
        string tenantSlug,
        Guid tenantId,
        Guid opportunityId,
        int? daysSinceLastActivity = null,
        int overdueOpenTasks = 0,
        CancellationToken ct = default)
    {
        var qs =
            $"tenantId={tenantId}" +
            (daysSinceLastActivity is { } d ? $"&daysSinceLastActivity={d}" : string.Empty) +
            $"&overdueOpenTasks={overdueOpenTasks}";

        return GetAsync<NextBestActionMcpDto>(
            bearerToken, tenantSlug,
            $"/api/crm/opportunities/{opportunityId}/next-best-action?{qs}",
            ct);
    }
}

public sealed record OpportunityHealthFactorMcpDto(string Code, int Points, string Message);

public sealed record OpportunityHealthMcpDto(
    Guid OpportunityId,
    int? Score,
    string Band,
    string Status,
    int DaysInCurrentStage,
    IReadOnlyList<OpportunityHealthFactorMcpDto> Factors);

public sealed record NextBestActionMcpDto(
    Guid OpportunityId,
    int? HealthScore,
    string Band,
    string PrimaryActionCode,
    string PrimaryAction,
    IReadOnlyList<string> SupportingActions,
    IReadOnlyList<OpportunityHealthFactorMcpDto> Factors);
