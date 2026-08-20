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
        dispatcher.Stage(segment.DomainEvents);
        await db.SaveChangesAsync(ct);
        segment.ClearDomainEvents();
    }

    public async Task UpdateAsync(CampaignSegment segment, CancellationToken ct)
    {
        db.CampaignSegments.Update(segment);
        dispatcher.Stage(segment.DomainEvents);
        await db.SaveChangesAsync(ct);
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
        dispatcher.Stage(campaign.DomainEvents);
        await db.SaveChangesAsync(ct);
        campaign.ClearDomainEvents();
    }

    public async Task UpdateAsync(SingleSendCampaign campaign, CancellationToken ct)
    {
        db.SingleSendCampaigns.Update(campaign);
        dispatcher.Stage(campaign.DomainEvents);
        await db.SaveChangesAsync(ct);
        campaign.ClearDomainEvents();
    }

    public async Task DeleteAsync(SingleSendCampaign campaign, CancellationToken ct = default)
    {
        db.SingleSendCampaigns.Remove(campaign);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(WorkflowCampaign campaign, CancellationToken ct = default)
    {
        db.WorkflowCampaigns.Remove(campaign);
        await db.SaveChangesAsync(ct);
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
        dispatcher.Stage(campaign.DomainEvents);
        await db.SaveChangesAsync(ct);
        campaign.ClearDomainEvents();
    }

    public async Task UpdateAsync(WorkflowCampaign campaign, CancellationToken ct)
    {
        db.WorkflowCampaigns.Update(campaign);
        dispatcher.Stage(campaign.DomainEvents);
        await db.SaveChangesAsync(ct);
        campaign.ClearDomainEvents();
    }
    public async Task DeleteAsync(WorkflowCampaign campaign, CancellationToken ct)
    {
        db.WorkflowCampaigns.Remove(campaign);
        dispatcher.Stage(campaign.DomainEvents);
        await db.SaveChangesAsync(ct);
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
        dispatcher.Stage(enrollment.DomainEvents);
        await db.SaveChangesAsync(ct);
        enrollment.ClearDomainEvents();
    }

    public async Task UpdateAsync(CampaignEnrollment enrollment, CancellationToken ct = default)
    {
        db.CampaignEnrollments.Update(enrollment);
        dispatcher.Stage(enrollment.DomainEvents);
        await db.SaveChangesAsync(ct);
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

    public async Task AddAsync(CampaignResponse response, CancellationToken ct = default)
    {
        await db.CampaignResponses.AddAsync(response, ct);
        dispatcher.Stage(response.DomainEvents);
        await db.SaveChangesAsync(ct);
        response.ClearDomainEvents();
    }
}

internal sealed class SqlServerEmailTemplateRepository(
    MarketingDbContext db,
    CampaignOutboxDispatcher dispatcher)
    : IEmailTemplateRepository
{
    public async Task<EmailTemplate?> FindByIdAsync(
        EmailTemplateId id, TenantId tenantId, CancellationToken ct) =>
        await db.EmailTemplates
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<EmailTemplate>> ListByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct) =>
        await db.EmailTemplates
            .Where(x => x.TenantId == tenantId && x.BusinessUnitId == businessUnitId)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);

    public async Task AddAsync(EmailTemplate template, CancellationToken ct)
    {
        await db.EmailTemplates.AddAsync(template, ct);
        dispatcher.Stage(template.DomainEvents);
        await db.SaveChangesAsync(ct);
        template.ClearDomainEvents();
    }

    public async Task UpdateAsync(EmailTemplate template, CancellationToken ct)
    {
        db.EmailTemplates.Update(template);
        dispatcher.Stage(template.DomainEvents);
        await db.SaveChangesAsync(ct);
        template.ClearDomainEvents();
    }
}

// ---- CampaignSendAttempt (Session 2) ----
// No domain events on this aggregate (see CampaignAggregates.cs), so no
// dispatcher.Stage() call here -- that's deliberate, not an omission. This
// repository is plain persistence, nothing more.

internal sealed class SqlServerCampaignSendAttemptRepository(MarketingDbContext db)
    : ICampaignSendAttemptRepository
{
    public async Task<IReadOnlyList<CampaignSendAttempt>> GetByCampaignIdAsync(
        Guid campaignId, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignSendAttempts
            .Where(x => x.TenantId == tenantId && x.CampaignId == campaignId)
            .ToListAsync(ct);

    // NEW — open tracking. Was previously missing here entirely (accidentally
    // added to SqlServerCampaignSegmentRepository instead, which doesn't even
    // implement this interface — that's what CS0535 was pointing at).
    public async Task<CampaignSendAttempt?> GetByIdAsync(
        CampaignSendAttemptId id, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignSendAttempts
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task AddRangeAsync(IEnumerable<CampaignSendAttempt> attempts, CancellationToken ct)
    {
        await db.CampaignSendAttempts.AddRangeAsync(attempts, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(CampaignSendAttempt attempt, CancellationToken ct)
    {
        db.CampaignSendAttempts.Update(attempt);
        await db.SaveChangesAsync(ct);
    }
}