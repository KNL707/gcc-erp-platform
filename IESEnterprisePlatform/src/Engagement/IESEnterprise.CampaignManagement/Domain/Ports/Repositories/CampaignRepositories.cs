using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Ports.Repositories;

// Interfaces ONLY in this file — implementations in Infrastructure/Persistence/Repositories/ (rule 5.5)

public interface ICampaignSegmentRepository
{
    Task<CampaignSegment?> FindByIdAsync(CampaignSegmentId id, TenantId tenantId, CancellationToken ct);
    Task<IReadOnlyList<CampaignSegment>> ListByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct);
    Task AddAsync(CampaignSegment segment, CancellationToken ct);
    Task UpdateAsync(CampaignSegment segment, CancellationToken ct);
}

public interface ISingleSendCampaignRepository
{
    Task<SingleSendCampaign?> FindByIdAsync(SingleSendCampaignId id, TenantId tenantId, CancellationToken ct);
    Task<IReadOnlyList<SingleSendCampaign>> ListByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct);
    Task AddAsync(SingleSendCampaign campaign, CancellationToken ct);
    Task UpdateAsync(SingleSendCampaign campaign, CancellationToken ct);
    /// <summary>Permanently removes a Draft campaign. Guard Status == Draft in handler before calling.</summary>
    Task DeleteAsync(SingleSendCampaign campaign, CancellationToken ct);
}

public interface IWorkflowCampaignRepository
{
    Task<WorkflowCampaign?> FindByIdAsync(WorkflowCampaignId id, TenantId tenantId, CancellationToken ct);
    Task<IReadOnlyList<WorkflowCampaign>> ListByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct);
    Task AddAsync(WorkflowCampaign campaign, CancellationToken ct);
    Task UpdateAsync(WorkflowCampaign campaign, CancellationToken ct);
    /// <summary>Permanently removes a Draft campaign. Guard Status == Draft in handler before calling.</summary>
    Task DeleteAsync(WorkflowCampaign campaign, CancellationToken ct);
}

public interface ICampaignEnrollmentRepository
{
    Task<CampaignEnrollment?> FindByIdAsync(CampaignEnrollmentId id, TenantId tenantId, CancellationToken ct);
    Task<IReadOnlyList<CampaignEnrollment>> FindByWorkflowCampaignAsync(Guid workflowCampaignId, TenantId tenantId, CancellationToken ct);
    Task AddAsync(CampaignEnrollment enrollment, CancellationToken ct);
    Task UpdateAsync(CampaignEnrollment enrollment, CancellationToken ct);
}

public interface ICampaignResponseRepository
{
    Task<CampaignResponse?> FindByIdAsync(CampaignResponseId id, TenantId tenantId, CancellationToken ct);
    Task<IReadOnlyList<CampaignResponse>> FindByCampaignAsync(Guid campaignId, TenantId tenantId, CancellationToken ct);
    Task AddAsync(CampaignResponse response, CancellationToken ct);   // immutable — no UpdateAsync
}