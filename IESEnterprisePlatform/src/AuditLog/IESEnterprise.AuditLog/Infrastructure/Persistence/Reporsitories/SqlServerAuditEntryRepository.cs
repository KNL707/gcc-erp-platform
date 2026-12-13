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

    public async Task<IReadOnlyList<AuditEntry>> ListMyAiActivityAsync(
        TenantId tenantId, string tenantSlug, Guid userId, int take, CancellationToken ct = default)
    {
        if (take < 1) take = 1;
        if (take > 200) take = 200;

        await using var db = await dbResolver.CreateFor(tenantSlug, ct);

        return await db.AuditEntries.AsNoTracking()
            .Where(e => EF.Property<TenantId>(e, "TenantId") == tenantId)
            .Where(e =>
                e.ChangeOrigin == "AiAgent"
                || (e.ChangeOrigin == "System" && e.ParentCorrelationId != null))
            .Where(e =>
                e.RequestedByUserId == userId
                || e.ApprovedByUserId == userId
                || e.ActorUserId == userId)
            .OrderByDescending(e => e.OccurredAt)
            .Take(take)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AuditEntry>> ListAiAuditExplorerAsync(
        TenantId tenantId,
        string tenantSlug,
        Guid callerUserId,
        bool canReadAll,
        IReadOnlyList<Guid> effectiveBusinessUnitIds,
        string? changeOrigin,
        string? feature,
        string? path,
        string? entityType,
        Guid? actorUserId,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int take,
        CancellationToken ct = default)
    {
        if (take < 1) take = 1;
        if (take > 500) take = 500;

        await using var db = await dbResolver.CreateFor(tenantSlug, ct);

        var query = db.AuditEntries.AsNoTracking()
            .Where(e => EF.Property<TenantId>(e, "TenantId") == tenantId)
            .Where(e =>
                e.ChangeOrigin == "AiAgent"
                || (e.ChangeOrigin == "System" && e.ParentCorrelationId != null));

        if (!string.IsNullOrWhiteSpace(changeOrigin))
            query = query.Where(e => e.ChangeOrigin == changeOrigin);

        if (!string.IsNullOrWhiteSpace(feature))
            query = query.Where(e => e.Feature != null && e.Feature.Contains(feature));

        if (!string.IsNullOrWhiteSpace(path))
            query = query.Where(e => e.Path == path);

        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(e => e.EntityType == entityType);

        if (actorUserId is Guid actor)
            query = query.Where(e =>
                e.ActorUserId == actor
                || e.RequestedByUserId == actor
                || e.ApprovedByUserId == actor);

        if (fromUtc is not null)
            query = query.Where(e => e.OccurredAt >= fromUtc);
        if (toUtc is not null)
            query = query.Where(e => e.OccurredAt <= toUtc);

        if (!canReadAll)
        {
            query = query.Where(e =>
                e.RequestedByUserId == callerUserId
                || e.ApprovedByUserId == callerUserId
                || e.ActorUserId == callerUserId);
        }

        if (effectiveBusinessUnitIds.Count > 0)
        {
            var bus = effectiveBusinessUnitIds.ToList();
            query = query.Where(e =>
                e.BusinessUnitId == null || bus.Contains(e.BusinessUnitId.Value));
        }

        return await query
            .OrderByDescending(e => e.OccurredAt)
            .Take(take)
            .ToListAsync(ct);
    }
}
