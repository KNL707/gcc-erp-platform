namespace IESEnterprise.McpServer.Services;

/// <summary>P6 — campaign segment create (draft only; no send).</summary>
public sealed partial class McpApiClient
{
    public Task<Guid> CreateSegmentAsync(
        string bearerToken, string tenantSlug, CreateCampaignSegmentRequest request,
        CancellationToken ct = default) =>
        PostAsync<CreateCampaignSegmentRequest, Guid>(
            bearerToken, tenantSlug, "/api/campaigns/segments", request, ct);
}

public sealed record CreateCampaignSegmentRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string Description,
    int SourceType,
    string ExternalReferenceId);
