using IESEnterprise.AuditLog.Domain.Aggregates;
using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.AuditLog.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Outbox;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.AuditLog.Infrastructure.Persistence.Repositories;

public sealed class SqlServerAuditEntryRepository(
    IAuditLogDbContextResolver dbResolver, IOutboxDispatcher dispatcher) : IAuditEntryRepository
{
    public async Task AddAsync(AuditEntry entry, string tenantSlug, CancellationToken ct = default)
    {
        // FIXED — CreateFor is now async (see AuditLogDbContextResolver.cs,
        // RLS_Standard_Pool_Plan_Tenancy_v2.md Session 1.5/2), so it must be
        // awaited before the resulting AuditLogDbContext can be used.
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        await db.AuditEntries.AddAsync(entry, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(entry.DomainEvents, ct);
        entry.ClearDomainEvents();
    }

    public async Task<AuditEntry?> FindByIdAsync(
        AuditEntryId id, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        return await db.AuditEntries.FirstOrDefaultAsync(
            e => EF.Property<AuditEntryId>(e, "Id") == id
              && EF.Property<TenantId>(e, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<AuditEntry>> ListByTenantAsync(
        TenantId tenantId, string tenantSlug, Guid? businessUnitId, string? sourceContext,
        DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);

        var query = db.AuditEntries.AsNoTracking()
            .Where(e => EF.Property<TenantId>(e, "TenantId") == tenantId);

        if (businessUnitId is not null) query = query.Where(e => e.BusinessUnitId == businessUnitId);
        if (!string.IsNullOrWhiteSpace(sourceContext)) query = query.Where(e => e.SourceContext == sourceContext);
        if (from is not null) query = query.Where(e => e.OccurredAt >= from);
        if (to is not null) query = query.Where(e => e.OccurredAt <= to);

        return await query
            .OrderByDescending(e => e.OccurredAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
    }
    public async Task<IReadOnlyList<AuditEntry>> GetByEntityAsync(
    TenantId tenantId, string tenantSlug, string entityType, Guid entityId, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        var entityIdString = entityId.ToString();

        // FromSqlInterpolated on the DbSet (NOT Database.SqlQuery<T>, which
        // builds an ad-hoc model via AdHocMapper and doesn't know AuditEntryId's
        // HasConversion — that's what's throwing above). FromSqlInterpolated
        // composes against the real, already-configured model.
        return await db.AuditEntries
            .FromSqlInterpolated($"""
            SELECT * FROM audit.AuditEntries
            WHERE TenantId = {tenantId.Value}
              AND EntityType = {entityType}
              AND EntityId = {entityIdString}
            """)
            .AsNoTracking()
            .OrderByDescending(e => e.OccurredAt)
            .ToListAsync(ct);
    }

    public async Task<long> SumAiTokensSinceAsync(
        TenantId tenantId, string tenantSlug, DateTimeOffset since, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);

        // Scalar projection, so Database.SqlQuery<long> is safe here (the AdHocMapper problem in
        // GetByEntityAsync only affects entity types with HasConversion-mapped IDs). The column must be
        // aliased "Value" for SqlQuery<primitive>.
        var tenantGuid = tenantId.Value;

        var rows = await db.Database.SqlQuery<long>($"""
            SELECT ISNULL(SUM(TRY_CAST(JSON_VALUE(DetailsJson, '$.totalTokens') AS bigint)), 0) AS [Value]
            FROM audit.AuditEntries
            WHERE TenantId = {tenantGuid}
              AND OccurredAt >= {since}
              AND SourceContext = 'AiOrchestration'
              AND Action = 'AiTokensUsed'
            """).ToListAsync(ct);
        return rows.FirstOrDefault();
    }
}
