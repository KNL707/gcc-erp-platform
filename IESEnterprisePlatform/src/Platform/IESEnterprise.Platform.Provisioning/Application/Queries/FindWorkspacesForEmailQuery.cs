using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.Platform.Provisioning.Application.Queries;

public sealed record FindWorkspacesForEmailQuery(string Email) : IQuery<IReadOnlyList<WorkspaceSummaryDto>>;

public sealed record WorkspaceSummaryDto(string TenantSlug, string CompanyName);

internal sealed class FindWorkspacesForEmailHandler(
    ITenantUserDirectoryRepository directoryRepository,
    ITenantRepository tenantRepository)
    : IQueryHandler<FindWorkspacesForEmailQuery, IReadOnlyList<WorkspaceSummaryDto>>
{
    public async Task<IReadOnlyList<WorkspaceSummaryDto>> Handle(
        FindWorkspacesForEmailQuery query, CancellationToken ct)
    {
        var normalised = query.Email.Trim().ToLowerInvariant();
        var entries = await directoryRepository.FindByEmailAsync(normalised, ct);

        if (entries.Count == 0) return Array.Empty<WorkspaceSummaryDto>();

        var results = new List<WorkspaceSummaryDto>();
        foreach (var entry in entries)
        {
            var tenant = await tenantRepository.FindByIdAsync(new TenantId(entry.TenantId), ct);
            if (tenant is not null)
                results.Add(new WorkspaceSummaryDto(entry.TenantSlug, tenant.CompanyName));
        }
        return results;
    }
}