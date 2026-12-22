using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

public sealed record CustomFieldDefinitionDto(
    Guid Id, string EntityType, string FieldKey, string DisplayName,
    string DataType, bool IsRequired, bool IsActive, string? OptionsJson, int SortOrder);

public sealed record CustomFieldValueDto(
    string FieldKey, string ValueJson, DateTimeOffset UpdatedAt);

[Permission("CustomField:Read")]
public sealed record ListCustomFieldDefinitionsQuery(
    Guid TenantId, string EntityType) : IRequest<IReadOnlyList<CustomFieldDefinitionDto>>;

internal sealed class ListCustomFieldDefinitionsHandler(CrmDbContext db)
    : IRequestHandler<ListCustomFieldDefinitionsQuery, IReadOnlyList<CustomFieldDefinitionDto>>
{
    public async Task<IReadOnlyList<CustomFieldDefinitionDto>> Handle(
        ListCustomFieldDefinitionsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var entityType = query.EntityType.Trim();
        var rows = await db.CustomFieldDefinitions.AsNoTracking()
            .Where(d => EF.Property<TenantId>(d, "TenantId") == tenantId
                     && d.EntityType == entityType)
            .OrderBy(d => d.SortOrder).ThenBy(d => d.DisplayName)
            .ToListAsync(ct);
        return rows.Select(d => new CustomFieldDefinitionDto(
            d.Id, d.EntityType, d.FieldKey, d.DisplayName,
            d.DataType.ToString(), d.IsRequired, d.IsActive, d.OptionsJson, d.SortOrder)).ToList();
    }
}

[Permission("CustomField:Read")]
public sealed record GetCustomFieldValuesQuery(
    Guid TenantId, string EntityType, Guid EntityId) : IRequest<IReadOnlyList<CustomFieldValueDto>>;

internal sealed class GetCustomFieldValuesHandler(CrmDbContext db)
    : IRequestHandler<GetCustomFieldValuesQuery, IReadOnlyList<CustomFieldValueDto>>
{
    public async Task<IReadOnlyList<CustomFieldValueDto>> Handle(
        GetCustomFieldValuesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var rows = await db.CustomFieldValues.AsNoTracking()
            .Where(v => EF.Property<TenantId>(v, "TenantId") == tenantId
                     && v.EntityType == query.EntityType.Trim()
                     && v.EntityId == query.EntityId)
            .ToListAsync(ct);
        return rows.Select(v => new CustomFieldValueDto(v.FieldKey, v.ValueJson, v.UpdatedAt)).ToList();
    }
}
