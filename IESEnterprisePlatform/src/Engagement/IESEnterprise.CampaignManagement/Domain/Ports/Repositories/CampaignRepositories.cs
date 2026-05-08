using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Ports.Repositories;

public interface ICampaignSegmentRepository
{
    Task<CampaignSegment?> FindByIdAsync(CampaignSegmentId id, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(CampaignSegment segment, CancellationToken ct = default);
    Task UpdateAsync(CampaignSegment segment, CancellationToken ct = default);
}

public interface ISingleSendCampaignRepository
{
    Task<SingleSendCampaign?> FindByIdAsync(SingleSendCampaignId id, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(SingleSendCampaign campaign, CancellationToken ct = default);
    Task UpdateAsync(SingleSendCampaign campaign, CancellationToken ct = default);
}

public interface IWorkflowCampaignRepository
{
    Task<WorkflowCampaign?> FindByIdAsync(WorkflowCampaignId id, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(WorkflowCampaign campaign, CancellationToken ct = default);
    Task UpdateAsync(WorkflowCampaign campaign, CancellationToken ct = default);
}

public interface ICampaignEnrollmentRepository
{
    Task<CampaignEnrollment?> FindByIdAsync(CampaignEnrollmentId id, TenantId tenantId, CancellationToken ct = default);

    /// <summary>
    /// Returns an existing active enrollment for the given contact in a campaign, if any.
    /// Used to prevent duplicate enrollments.
    /// </summary>
    Task<CampaignEnrollment?> FindActiveByContactAsync(
        WorkflowCampaignId campaignId, Guid contactId, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(CampaignEnrollment enrollment, CancellationToken ct = default);
    Task UpdateAsync(CampaignEnrollment enrollment, CancellationToken ct = default);
}

public interface ICampaignResponseRepository
{
    Task<CampaignResponse?> FindByIdAsync(CampaignResponseId id, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(CampaignResponse response, CancellationToken ct = default);
}
