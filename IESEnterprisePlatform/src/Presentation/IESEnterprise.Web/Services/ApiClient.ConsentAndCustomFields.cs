namespace IESEnterprise.Web.Services;

/// <summary>
/// CM-8 / CM-9 client helpers for Customer workspace.
/// Routes: GET /api/crm/consents, GET /api/crm/custom-fields/values
/// </summary>
public sealed partial class ApiClient
{
    public Task<IReadOnlyList<ConsentStatusClientDto>?> ListConsentsForSubjectAsync(
        Guid tenantId,
        string subjectType,
        Guid subjectId,
        CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ConsentStatusClientDto>>(
            $"/api/crm/consents?tenantId={tenantId}&subjectType={Uri.EscapeDataString(subjectType)}&subjectId={subjectId}",
            ct);

    public Task<IReadOnlyList<CustomFieldValueClientDto>?> GetCustomFieldValuesAsync(
        Guid tenantId,
        string entityType,
        Guid entityId,
        CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CustomFieldValueClientDto>>(
            $"/api/crm/custom-fields/values?tenantId={tenantId}&entityType={Uri.EscapeDataString(entityType)}&entityId={entityId}",
            ct);

    public Task<IReadOnlyList<CustomFieldDefinitionClientDto>?> ListCustomFieldDefinitionsAsync(
        Guid tenantId,
        string entityType,
        CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CustomFieldDefinitionClientDto>>(
            $"/api/crm/custom-fields/definitions?tenantId={tenantId}&entityType={Uri.EscapeDataString(entityType)}",
            ct);
}

public sealed record ConsentStatusClientDto(
    string Channel,
    string Status,
    string ChannelAddressNormalized,
    string LegalBasis,
    DateTimeOffset CapturedAt,
    string? Source,
    Guid? SubjectId = null,
    string? SubjectType = null);

public sealed record CustomFieldValueClientDto(
    string FieldKey,
    string ValueJson,
    DateTimeOffset UpdatedAt);

public sealed record CustomFieldDefinitionClientDto(
    Guid Id,
    string EntityType,
    string FieldKey,
    string DisplayName,
    string DataType,
    bool IsRequired,
    bool IsActive,
    string? OptionsJson,
    int SortOrder);
