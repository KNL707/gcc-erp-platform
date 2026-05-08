using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Messaging;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerCampaignSegmentRepository(MarketingDbContext context)
    : ICampaignSegmentRepository
{
    public async Task<CampaignSegment?> FindByIdAsync(
        CampaignSegmentId id, TenantId tenantId, CancellationToken ct = default)
        => await context.CampaignSegments
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task AddAsync(CampaignSegment segment, CancellationToken ct = default)
    {
        await context.CampaignSegments.AddAsync(segment, ct);
        await context.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(CampaignSegment segment, CancellationToken ct = default)
    {
        context.CampaignSegments.Update(segment);
        await context.SaveChangesAsync(ct);
    }
}

internal sealed class SqlServerSingleSendCampaignRepository(MarketingDbContext context)
    : ISingleSendCampaignRepository
{
    public async Task<SingleSendCampaign?> FindByIdAsync(
        SingleSendCampaignId id, TenantId tenantId, CancellationToken ct = default)
        => await context.SingleSendCampaigns
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task AddAsync(SingleSendCampaign campaign, CancellationToken ct = default)
    {
        await context.SingleSendCampaigns.AddAsync(campaign, ct);
        await context.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(SingleSendCampaign campaign, CancellationToken ct = default)
    {
        context.SingleSendCampaigns.Update(campaign);
        await context.SaveChangesAsync(ct);
    }
}

internal sealed class SqlServerWorkflowCampaignRepository(MarketingDbContext context)
    : IWorkflowCampaignRepository
{
    public async Task<WorkflowCampaign?> FindByIdAsync(
        WorkflowCampaignId id, TenantId tenantId, CancellationToken ct = default)
        => await context.WorkflowCampaigns
            .Include(x => x.Steps)
                .ThenInclude(s => s.Transitions)
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task AddAsync(WorkflowCampaign campaign, CancellationToken ct = default)
    {
        await context.WorkflowCampaigns.AddAsync(campaign, ct);
        await context.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(WorkflowCampaign campaign, CancellationToken ct = default)
    {
        context.WorkflowCampaigns.Update(campaign);
        await context.SaveChangesAsync(ct);
    }
}

internal sealed class SqlServerCampaignEnrollmentRepository(MarketingDbContext context)
    : ICampaignEnrollmentRepository
{
    public async Task<CampaignEnrollment?> FindByIdAsync(
        CampaignEnrollmentId id, TenantId tenantId, CancellationToken ct = default)
        => await context.CampaignEnrollments
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task<CampaignEnrollment?> FindActiveByContactAsync(
        WorkflowCampaignId campaignId, Guid contactId, TenantId tenantId, CancellationToken ct = default)
        => await context.CampaignEnrollments
            .FirstOrDefaultAsync(x =>
                x.WorkflowCampaignId == campaignId &&
                x.ContactId          == contactId  &&
                x.TenantId           == tenantId   &&
                x.Status != EnrollmentStatus.Completed &&
                x.Status != EnrollmentStatus.Exited, ct);

    public async Task AddAsync(CampaignEnrollment enrollment, CancellationToken ct = default)
    {
        await context.CampaignEnrollments.AddAsync(enrollment, ct);
        await context.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(CampaignEnrollment enrollment, CancellationToken ct = default)
    {
        context.CampaignEnrollments.Update(enrollment);
        await context.SaveChangesAsync(ct);
    }
}

internal sealed class SqlServerCampaignResponseRepository(
    MarketingDbContext      context,
    CampaignOutboxDispatcher dispatcher)
    : ICampaignResponseRepository
{
    public async Task<CampaignResponse?> FindByIdAsync(
        CampaignResponseId id, TenantId tenantId, CancellationToken ct = default)
        => await context.CampaignResponses
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);

    public async Task AddAsync(CampaignResponse response, CancellationToken ct = default)
    {
        await context.CampaignResponses.AddAsync(response, ct);
        await context.SaveChangesAsync(ct);

        // Dispatch cross-context domain events to MassTransit Outbox after successful save
        await dispatcher.DispatchAsync(response.DomainEvents, ct);
        response.ClearDomainEvents();
    }
}
