using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;

public sealed class SqlServerAiFieldValueRepository(
    ICrmDbContextResolver dbResolver,
    CrmDbContext ambientDb) : IAiFieldValueRepository
{
    public async Task<AiFieldValue?> FindByEntityAsync(
        string entityType, Guid entityId, string fieldKey, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        return await db.Set<AiFieldValue>()
            .Where(v => EF.Property<TenantId>(v, "TenantId") == tenantId
                     && v.EntityType == entityType && v.EntityId == entityId && v.FieldKey == fieldKey)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, AiFieldValue>> GetByEntityIdsAsync(
        string entityType, IReadOnlyCollection<Guid> entityIds, string fieldKey,
        TenantId tenantId, string tenantSlug, CancellationToken ct = default)
    {
        if (entityIds.Count == 0)
            return new Dictionary<Guid, AiFieldValue>();

        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        var values = await db.Set<AiFieldValue>()
            .Where(v => EF.Property<TenantId>(v, "TenantId") == tenantId
                     && v.EntityType == entityType && entityIds.Contains(v.EntityId) && v.FieldKey == fieldKey)
            .ToListAsync(ct);

        return values.ToDictionary(v => v.EntityId, v => v);
    }

    // Ambient-context overload — reuses the request's already-open CrmDbContext
    // instead of opening a second one via ICrmDbContextResolver. Safe to inject
    // CrmDbContext directly here alongside the resolver: this repository is
    // registered Scoped, matching CrmDbContext's own Scoped lifetime, so there's
    // no captive-dependency risk (rule: never inject Scoped into Singleton).
    public async Task<AiFieldValue?> FindByEntityForRequestAsync(
        string entityType, Guid entityId, string fieldKey, TenantId tenantId, CancellationToken ct = default)
    {
        return await ambientDb.Set<AiFieldValue>()
            .Where(v => EF.Property<TenantId>(v, "TenantId") == tenantId
                     && v.EntityType == entityType && v.EntityId == entityId && v.FieldKey == fieldKey)
            .FirstOrDefaultAsync(ct);
    }

    public async Task UpsertAsync(AiFieldValue value, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        var sql = """
            MERGE crm.AiFieldValues AS target
            USING (SELECT @TenantId AS TenantId, @EntityType AS EntityType,
                          @EntityId AS EntityId, @FieldKey AS FieldKey) AS src
            ON target.TenantId = src.TenantId AND target.EntityType = src.EntityType
               AND target.EntityId = src.EntityId AND target.FieldKey = src.FieldKey
            WHEN MATCHED THEN
                UPDATE SET ValueJson = @ValueJson, Confidence = @Confidence,
                           ModelUsed = @ModelUsed, GeneratedAt = @GeneratedAt, IsStale = @IsStale
            WHEN NOT MATCHED THEN
                INSERT (Id, TenantId, BusinessUnitId, EntityType, EntityId, FieldKey,
                        ValueJson, Confidence, ModelUsed, GeneratedAt, IsStale)
                VALUES (@Id, @TenantId, @BusinessUnitId, @EntityType, @EntityId, @FieldKey,
                        @ValueJson, @Confidence, @ModelUsed, @GeneratedAt, @IsStale);
            """;

        await db.Database.ExecuteSqlRawAsync(sql,
        [
            new SqlParameter("@Id", value.Id.Value),
            new SqlParameter("@TenantId", value.TenantId.Value),
            new SqlParameter("@BusinessUnitId", value.BusinessUnitId),
            new SqlParameter("@EntityType", value.EntityType),
            new SqlParameter("@EntityId", value.EntityId),
            new SqlParameter("@FieldKey", value.FieldKey),
            new SqlParameter("@ValueJson", value.ValueJson),
            new SqlParameter("@Confidence", (object?)value.Confidence ?? DBNull.Value),
            new SqlParameter("@ModelUsed", value.ModelUsed),
            new SqlParameter("@GeneratedAt", value.GeneratedAt),
            new SqlParameter("@IsStale", value.IsStale),
        ], ct);
    }

    public async Task MarkStaleAsync(
        string entityType, Guid entityId, string fieldKey, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE crm.AiFieldValues SET IsStale = 1 WHERE TenantId = @TenantId AND EntityType = @EntityType AND EntityId = @EntityId AND FieldKey = @FieldKey;",
            [
                new SqlParameter("@TenantId", tenantId.Value),
                new SqlParameter("@EntityType", entityType),
                new SqlParameter("@EntityId", entityId),
                new SqlParameter("@FieldKey", fieldKey),
            ], ct);
    }
}