using System.Text.Json;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

[Permission("CustomField:Manage")]
public sealed record CreateCustomFieldDefinitionCommand(
    Guid TenantId,
    string EntityType,
    string FieldKey,
    string DisplayName,
    CustomFieldDataType DataType,
    bool IsRequired = false,
    string? OptionsJson = null,
    int SortOrder = 0) : IRequest<Guid>;

internal sealed class CreateCustomFieldDefinitionHandler(CrmDbContext db)
    : IRequestHandler<CreateCustomFieldDefinitionCommand, Guid>
{
    public async Task<Guid> Handle(CreateCustomFieldDefinitionCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var key = command.FieldKey.Trim().ToLowerInvariant();
        var entityType = command.EntityType.Trim();
        var exists = await db.CustomFieldDefinitions.AnyAsync(d =>
            EF.Property<TenantId>(d, "TenantId") == tenantId
            && d.EntityType == entityType
            && d.FieldKey == key, ct);
        if (exists)
            throw new InvalidOperationException(
                $"Custom field '{key}' already exists for {entityType}.");

        var def = CustomFieldDefinition.Create(
            tenantId, entityType, command.FieldKey, command.DisplayName,
            command.DataType, command.IsRequired, command.OptionsJson, command.SortOrder);
        await db.CustomFieldDefinitions.AddAsync(def, ct);
        await db.SaveChangesAsync(ct);
        return def.Id;
    }
}

[Permission("CustomField:Manage")]
public sealed record UpdateCustomFieldDefinitionCommand(
    Guid TenantId,
    Guid DefinitionId,
    string DisplayName,
    bool IsRequired,
    bool IsActive,
    string? OptionsJson = null,
    int SortOrder = 0) : IRequest;

internal sealed class UpdateCustomFieldDefinitionHandler(CrmDbContext db)
    : IRequestHandler<UpdateCustomFieldDefinitionCommand>
{
    public async Task Handle(UpdateCustomFieldDefinitionCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var def = await db.CustomFieldDefinitions.FirstOrDefaultAsync(d =>
            d.Id == command.DefinitionId
            && EF.Property<TenantId>(d, "TenantId") == tenantId, ct)
            ?? throw new InvalidOperationException("Custom field definition not found.");
        def.Update(command.DisplayName, command.IsRequired, command.IsActive,
            command.OptionsJson, command.SortOrder);
        await db.SaveChangesAsync(ct);
    }
}

[Permission("CustomField:Manage")]
public sealed record SetCustomFieldValueCommand(
    Guid TenantId,
    string EntityType,
    Guid EntityId,
    string FieldKey,
    string ValueJson,
    Guid? ActorUserId = null) : IRequest;

internal sealed class SetCustomFieldValueHandler(CrmDbContext db)
    : IRequestHandler<SetCustomFieldValueCommand>
{
    private static readonly HashSet<string> AllowedEntities =
        new(StringComparer.OrdinalIgnoreCase) { "Account", "Contact", "Lead", "Opportunity" };

    public async Task Handle(SetCustomFieldValueCommand command, CancellationToken ct)
    {
        if (!AllowedEntities.Contains(command.EntityType))
            throw new InvalidOperationException(
                $"EntityType '{command.EntityType}' is not supported in CRM custom fields.");

        var tenantId = new TenantId(command.TenantId);
        var key = command.FieldKey.Trim().ToLowerInvariant();
        var entityType = command.EntityType.Trim();

        var def = await db.CustomFieldDefinitions.AsNoTracking().FirstOrDefaultAsync(d =>
            EF.Property<TenantId>(d, "TenantId") == tenantId
            && d.EntityType == entityType
            && d.FieldKey == key
            && d.IsActive, ct)
            ?? throw new InvalidOperationException(
                $"Active definition '{key}' not found for {entityType}.");

        CustomFieldValueValidator.Validate(def, command.ValueJson);

        var existing = await db.CustomFieldValues.FirstOrDefaultAsync(v =>
            EF.Property<TenantId>(v, "TenantId") == tenantId
            && v.EntityType == entityType
            && v.EntityId == command.EntityId
            && v.FieldKey == key, ct);

        if (existing is null)
        {
            var row = CustomFieldValue.Create(
                tenantId, entityType, command.EntityId, key, command.ValueJson, command.ActorUserId);
            await db.CustomFieldValues.AddAsync(row, ct);
        }
        else
        {
            existing.SetValue(command.ValueJson, command.ActorUserId);
        }

        await db.SaveChangesAsync(ct);
    }
}

internal static class CustomFieldValueValidator
{
    public static void Validate(CustomFieldDefinition def, string valueJson)
    {
        using var doc = JsonDocument.Parse(valueJson);
        var root = doc.RootElement;
        switch (def.DataType)
        {
            case CustomFieldDataType.Text:
                if (root.ValueKind != JsonValueKind.String)
                    throw new InvalidOperationException($"Field '{def.FieldKey}' expects a JSON string.");
                if (def.IsRequired && string.IsNullOrWhiteSpace(root.GetString()))
                    throw new InvalidOperationException($"Field '{def.FieldKey}' is required.");
                break;
            case CustomFieldDataType.Number:
                if (root.ValueKind is not JsonValueKind.Number)
                    throw new InvalidOperationException($"Field '{def.FieldKey}' expects a JSON number.");
                break;
            case CustomFieldDataType.Boolean:
                if (root.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new InvalidOperationException($"Field '{def.FieldKey}' expects a JSON boolean.");
                break;
            case CustomFieldDataType.Date:
                if (root.ValueKind != JsonValueKind.String
                    || !DateOnly.TryParse(root.GetString(), out _))
                    throw new InvalidOperationException($"Field '{def.FieldKey}' expects an ISO date string.");
                break;
            case CustomFieldDataType.Json:
                break;
            default:
                throw new InvalidOperationException($"Unsupported data type {def.DataType}.");
        }
    }
}
