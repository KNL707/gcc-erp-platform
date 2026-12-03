using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Ports.Repositories;

public interface IEmailSuppressionRepository
{
    Task<bool> IsSuppressedAsync(TenantId tenantId, string email, CancellationToken ct = default);

    Task UpsertAsync(EmailSuppression suppression, CancellationToken ct = default);

    Task<IReadOnlyList<string>> FilterSuppressedAsync(
        TenantId tenantId, IReadOnlyCollection<string> emails, CancellationToken ct = default);
}
