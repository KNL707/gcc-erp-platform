using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Entities;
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
    Task DeleteAsync(SingleSendCampaign campaign, CancellationToken ct);
}

public interface IWorkflowCampaignRepository
{
    Task<WorkflowCampaign?> FindByIdAsync(WorkflowCampaignId id, TenantId tenantId, CancellationToken ct);
    Task<IReadOnlyList<WorkflowCampaign>> ListByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct);
    Task AddAsync(WorkflowCampaign campaign, CancellationToken ct);
    Task UpdateAsync(WorkflowCampaign campaign, CancellationToken ct);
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
    Task AddAsync(CampaignResponse response, CancellationToken ct);
}

public interface IEmailTemplateRepository
{
    Task<EmailTemplate?> FindByIdAsync(EmailTemplateId id, TenantId tenantId, CancellationToken ct);
    Task<IReadOnlyList<EmailTemplate>> ListByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct);
    Task AddAsync(EmailTemplate template, CancellationToken ct);
    Task UpdateAsync(EmailTemplate template, CancellationToken ct);
}

public interface ICampaignSendAttemptRepository
{
    Task<IReadOnlyList<CampaignSendAttempt>> GetByCampaignIdAsync(
        Guid campaignId, TenantId tenantId, CancellationToken ct);

    Task<CampaignSendAttempt?> GetByIdAsync(
        CampaignSendAttemptId id, TenantId tenantId, CancellationToken ct);

    Task AddRangeAsync(IEnumerable<CampaignSendAttempt> attempts, CancellationToken ct);

    Task UpdateAsync(CampaignSendAttempt attempt, CancellationToken ct);
}

// ── CAM-BUDGET-1 ──────────────────────────────────────────────────────────────

public interface ICampaignSpendItemRepository
{
    Task<CampaignSpendItem?> FindByIdAsync(CampaignSpendItemId id, TenantId tenantId, CancellationToken ct);

    Task<IReadOnlyList<CampaignSpendItem>> ListByCampaignAsync(
        Guid campaignId, TenantId tenantId, CancellationToken ct);

    /// <summary>Sums non-deleted Actual and Committed amounts for utilization checks.</summary>
    Task<(decimal Actual, decimal Committed)> SumByCampaignAsync(
        Guid campaignId, TenantId tenantId, CancellationToken ct);

    Task AddAsync(CampaignSpendItem item, CancellationToken ct);
    Task UpdateAsync(CampaignSpendItem item, CancellationToken ct);
}
