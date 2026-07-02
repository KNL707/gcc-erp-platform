using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;

/// <summary>
/// Repository for OpportunityStageAttachment. Kept as its own interface file
/// (not merged into CrmRepositories.cs) so Session 2's implementation file
/// follows the same one-interface-file / one-implementation-file convention
/// already used for every other aggregate in this bounded context.
///
/// Query methods are expected to exclude soft-deleted rows (IsDeleted == false)
/// by default in the SqlServer implementation — callers needing deleted rows
/// (none currently planned) would need a dedicated method, not a flag, to keep
/// the default path safe.
/// </summary>
public interface IOpportunityStageAttachmentRepository
{
    Task AddAsync(OpportunityStageAttachment attachment, CancellationToken ct = default);

    Task<OpportunityStageAttachment?> FindByIdAsync(
        OpportunityStageAttachmentId id, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<OpportunityStageAttachment>> GetByOpportunityIdAsync(
        OpportunityId opportunityId, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<OpportunityStageAttachment>> GetByOpportunityAndStageAsync(
        OpportunityId opportunityId, string stage, TenantId tenantId, CancellationToken ct = default);

    /// <summary>
    /// Lightweight existence check — added in Session 2 after recognizing that
    /// GetByOpportunityAndStageAsync would otherwise load full rows (including
    /// the varbinary(max) FileData column) just to answer a yes/no question.
    /// This is the method Session 3's AdvanceOpportunityStageHandler stage-gate
    /// should call, not GetByOpportunityAndStageAsync.
    /// </summary>
    Task<bool> ExistsForOpportunityAndStageAsync(
        OpportunityId opportunityId, string stage, TenantId tenantId, CancellationToken ct = default);

    Task UpdateAsync(OpportunityStageAttachment attachment, CancellationToken ct = default);
}