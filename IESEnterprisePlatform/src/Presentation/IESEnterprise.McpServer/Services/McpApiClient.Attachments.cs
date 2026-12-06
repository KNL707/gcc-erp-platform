namespace IESEnterprise.McpServer.Services;

/// <summary>
/// P5-04 attachment helpers on the partial <see cref="McpApiClient"/>.
/// </summary>
public sealed partial class McpApiClient
{
    /// <summary>
    /// Attach a staged file by fileReferenceId (no base64 through the model).
    /// POST /api/crm/opportunities/{id}/attachments/by-ref
    /// </summary>
    public Task<Guid> UploadOpportunityAttachmentByRefAsync(
        string bearerToken, string tenantSlug, Guid opportunityId,
        Guid tenantId, Guid businessUnitId, Guid fileReferenceId, string stage,
        string? fileName = null, Guid uploadedByUserId = default, string? description = null,
        CancellationToken ct = default)
    {
        var body = new
        {
            tenantId,
            businessUnitId,
            fileReferenceId,
            stage,
            fileName,
            uploadedByUserId,
            description
        };
        return PostAsync<object, Guid>(
            bearerToken, tenantSlug,
            $"/api/crm/opportunities/{opportunityId}/attachments/by-ref",
            body, ct);
    }
}
