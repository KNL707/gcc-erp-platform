using IESEnterprise.AuditLog.Domain.Aggregates;
using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.AuditLog.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Outbox;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.AuditLog.Infrastructure.Persistence.Repositories;

public sealed class SqlServerAuditEntryRepository(
    AuditLogDbContext db, IOutboxDispatcher dispatcher) : IAuditEntryRepository
{
    public async Task AddAsync(AuditEntry entry, CancellationToken ct = default)
    {
        await db.AuditEntries.AddAsync(entry, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(entry.DomainEvents, ct);
        entry.ClearDomainEvents();
    }

    public async Task<AuditEntry?> FindByIdAsync(
        AuditEntryId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.AuditEntries.FirstOrDefaultAsync(
            e => EF.Property<Guid>(e, "Id") == id.Value
              && EF.Property<Guid>(e, "TenantId") == tenantId.Value, ct);

    public async Task<IReadOnlyList<AuditEntry>> ListByTenantAsync(
        TenantId tenantId, Guid? businessUnitId, string? sourceContext,
        DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = db.AuditEntries.AsNoTracking()
            .Where(e => EF.Property<Guid>(e, "TenantId") == tenantId.Value);

        if (businessUnitId is not null)
            query = query.Where(e => e.BusinessUnitId == businessUnitId);
        if (!string.IsNullOrWhiteSpace(sourceContext))
            query = query.Where(e => e.SourceContext == sourceContext);
        if (from is not null)
            query = query.Where(e => e.OccurredAt >= from);
        if (to is not null)
            query = query.Where(e => e.OccurredAt <= to);

        return await query
            .OrderByDescending(e => e.OccurredAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
    }
}