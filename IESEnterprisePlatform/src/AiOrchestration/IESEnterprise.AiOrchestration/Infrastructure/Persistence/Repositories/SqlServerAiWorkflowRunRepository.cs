using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.AiOrchestration.Infrastructure.Persistence;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Outbox;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.Build.Framework;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence.Repositories;

public sealed class SqlServerAiWorkflowRunRepository(
    IAiOrchestrationDbContextResolver dbResolver, IOutboxDispatcher dispatcher) : IAiWorkflowRunRepository
{
    public async Task AddAsync(AiWorkflowRun run, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        await db.AiWorkflowRuns.AddAsync(run, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(run.DomainEvents, ct);
        run.ClearDomainEvents();
    }

    public async Task<AiWorkflowRun?> FindByIdAsync(
        AiWorkflowRunId id, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);

        // ⚠️ RISK, per rule 5.35/5.36: Include() on an OwnsMany owned collection
        // combined with EF.Property<Guid> predicates has repeatedly crashed with
        // "Object must implement IConvertible" elsewhere in this codebase
        // (Sales/AuditLog). Test this FIRST before building anything on top of
        // it. If it throws: split into two queries — this LINQ call without
        // .Include(), then a second FromSqlInterpolated against
        // aiorch.AiWorkflowSteps WHERE AiWorkflowRunId = @id (same fix pattern
        // as SqlServerAuditEntryRepository.GetByEntityAsync).
        return await db.AiWorkflowRuns
            .Include(r => r.Steps)
            .Where(r => EF.Property<AiWorkflowRunId>(r, "Id") == id
                     && EF.Property<TenantId>(r, "TenantId") == tenantId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task UpdateAsync(AiWorkflowRun run, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);
        db.AiWorkflowRuns.Update(run);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(run.DomainEvents, ct);
        run.ClearDomainEvents();
    }

    public async Task<IReadOnlyList<AiWorkflowRun>> GetPendingApprovalsForUserAsync(
        Guid requestedByUserId, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);

        return await db.AiWorkflowRuns.AsNoTracking()
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId
                     && r.RequestedByUserId == requestedByUserId
                     && r.Status == AiWorkflowRunStatus.Draft)
            .ToListAsync(ct);
    }

        public async Task<IReadOnlyList<AiWorkflowRunSummaryRow>> GetPendingApprovalSummariesForUserAsync(
        Guid requestedByUserId, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
    {
        await using var db = await dbResolver.CreateFor(tenantSlug, ct);

        // Rule 5.35/5.36: OwnsMany (Steps) triggers EF's automatic owned-
        // navigation include on ANY query against AiWorkflowRun, regardless
        // of LINQ predicate shape — confirmed live crash (IConvertible/
        // Sanitize) on GetPendingApprovalsForUserAsync. Sidestepped here by
        // never materializing the aggregate at all — raw projection with a
        // scalar subquery for step count, same "go straight to raw SQL"
        // precedent as SqlServerAuditEntryRepository.GetByEntityAsync.
        return await db.Database
            .SqlQuery<AiWorkflowRunSummaryRow>($"""
                SELECT r.Id AS RunId, r.Goal, r.Status, r.CreatedAt,
                       (SELECT COUNT(*) FROM aiorch.AiWorkflowSteps s WHERE s.AiWorkflowRunId = r.Id) AS StepCount
                FROM aiorch.AiWorkflowRuns r
                WHERE r.TenantId = {tenantId.Value}
                  AND r.RequestedByUserId = {requestedByUserId}
                  AND r.Status = {nameof(AiWorkflowRunStatus.Draft)}
                """)
            .ToListAsync(ct);
    }

}