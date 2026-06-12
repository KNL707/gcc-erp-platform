using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

// ── CampaignSegment ───────────────────────────────────────────────────────────

internal sealed class SqlServerCampaignSegmentRepository(
    MarketingDbContext db,
    CampaignOutboxDispatcher dispatcher)
    : ICampaignSegmentRepository
{
    public async Task<CampaignSegment?> FindByIdAsync(
        CampaignSegmentId id, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignSegments
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<CampaignSegment>> ListByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignSegments
            .Where(x => x.TenantId == tenantId && x.BusinessUnitId == businessUnitId)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);

    public async Task AddAsync(CampaignSegment segment, CancellationToken ct)
    {
        await db.CampaignSegments.AddAsync(segment, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(segment.DomainEvents, ct);
        segment.ClearDomainEvents();
    }

    public async Task UpdateAsync(CampaignSegment segment, CancellationToken ct)
    {
        db.CampaignSegments.Update(segment);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(segment.DomainEvents, ct);
        segment.ClearDomainEvents();
    }
}

// ── SingleSendCampaign ────────────────────────────────────────────────────────

internal sealed class SqlServerSingleSendCampaignRepository(
    MarketingDbContext db,
    CampaignOutboxDispatcher dispatcher)
    : ISingleSendCampaignRepository
{
    public async Task<SingleSendCampaign?> FindByIdAsync(
        SingleSendCampaignId id, TenantId tenantId, CancellationToken ct) =>
        await db.SingleSendCampaigns
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<SingleSendCampaign>> ListByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct) =>
        await db.SingleSendCampaigns
            .Where(x => x.TenantId == tenantId && x.BusinessUnitId == businessUnitId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task AddAsync(SingleSendCampaign campaign, CancellationToken ct)
    {
        await db.SingleSendCampaigns.AddAsync(campaign, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(campaign.DomainEvents, ct);
        campaign.ClearDomainEvents();
    }

    public async Task UpdateAsync(SingleSendCampaign campaign, CancellationToken ct)
    {
        db.SingleSendCampaigns.Update(campaign);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(campaign.DomainEvents, ct);
        campaign.ClearDomainEvents();
    }
}

// ── WorkflowCampaign ──────────────────────────────────────────────────────────

internal sealed class SqlServerWorkflowCampaignRepository(
    MarketingDbContext db,
    CampaignOutboxDispatcher dispatcher)
    : IWorkflowCampaignRepository
{
    public async Task<WorkflowCampaign?> FindByIdAsync(
        WorkflowCampaignId id, TenantId tenantId, CancellationToken ct) =>
        await db.WorkflowCampaigns
            .Include(x => x.Steps)
            .Include(x => x.Transitions)
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<WorkflowCampaign>> ListByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct) =>
        await db.WorkflowCampaigns
            .Include(x => x.Steps)
            .Where(x => x.TenantId == tenantId && x.BusinessUnitId == businessUnitId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task AddAsync(WorkflowCampaign campaign, CancellationToken ct)
    {
        await db.WorkflowCampaigns.AddAsync(campaign, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(campaign.DomainEvents, ct);
        campaign.ClearDomainEvents();
    }

    public async Task UpdateAsync(WorkflowCampaign campaign, CancellationToken ct)
    {
        db.WorkflowCampaigns.Update(campaign);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(campaign.DomainEvents, ct);
        campaign.ClearDomainEvents();
    }
}

// ── CampaignEnrollment ────────────────────────────────────────────────────────

internal sealed class SqlServerCampaignEnrollmentRepository(
    MarketingDbContext db,
    CampaignOutboxDispatcher dispatcher)
    : ICampaignEnrollmentRepository
{
    public async Task<CampaignEnrollment?> FindByIdAsync(
        CampaignEnrollmentId id, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignEnrollments
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<CampaignEnrollment>> FindByWorkflowCampaignAsync(
        Guid workflowCampaignId, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignEnrollments
            .Where(x => x.TenantId == tenantId && x.WorkflowCampaignId == workflowCampaignId)
            .OrderBy(x => x.EnrolledAt)
            .ToListAsync(ct);

    public async Task AddAsync(CampaignEnrollment enrollment, CancellationToken ct)
    {
        await db.CampaignEnrollments.AddAsync(enrollment, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(enrollment.DomainEvents, ct);
        enrollment.ClearDomainEvents();
    }

    public async Task UpdateAsync(CampaignEnrollment enrollment, CancellationToken ct)
    {
        db.CampaignEnrollments.Update(enrollment);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(enrollment.DomainEvents, ct);
        enrollment.ClearDomainEvents();
    }
}

// ── CampaignResponse ──────────────────────────────────────────────────────────

internal sealed class SqlServerCampaignResponseRepository(
    MarketingDbContext db,
    CampaignOutboxDispatcher dispatcher)
    : ICampaignResponseRepository
{
    public async Task<CampaignResponse?> FindByIdAsync(
        CampaignResponseId id, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignResponses
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<CampaignResponse>> FindByCampaignAsync(
        Guid campaignId, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignResponses
            .Where(x => x.TenantId == tenantId && x.CampaignId == campaignId)
            .OrderByDescending(x => x.RecordedAt)
            .ToListAsync(ct);

    public async Task AddAsync(CampaignResponse response, CancellationToken ct)
    {
        // FIX: The MassTransit BusOutbox pattern intercepts IPublishEndpoint.Publish()
        // calls and holds them in memory, then writes them atomically to [platform].[OutboxMessage]
        // during SaveChangesAsync — inside the same implicit EF transaction.
        //
        // The CORRECT order is therefore:
        //   1. Stage the entity (AddAsync)
        //   2. Call DispatchAsync — this calls Publish(), which MassTransit intercepts
        //      and queues internally (nothing hits the DB yet)
        //   3. SaveChangesAsync — EF writes the entity row AND MassTransit writes the
        //      OutboxMessage row in the same transaction, then commits both atomically
        //
        // The WRONG pattern (previous code) was:
        //   BeginTransactionAsync → AddAsync → SaveChangesAsync → Publish() → CommitAsync
        //   SaveChangesAsync committed the EF transaction before Publish() was called,
        //   so MassTransit's interceptor had already run and the outbox row was never written.
        //   The manual BeginTransactionAsync made this worse by creating a nested scope
        //   that MassTransit's outbox did not recognise as its own transaction.

        await db.CampaignResponses.AddAsync(response, ct);
        await dispatcher.DispatchAsync(response.DomainEvents, ct); // Publish() intercepted here
        await db.SaveChangesAsync(ct);                             // entity + OutboxMessage written atomically
        response.ClearDomainEvents();
    }
}