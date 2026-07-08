using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

namespace IESEnterprise.Platform.Provisioning.Application.Queries.ListTenants;

/// <summary>
/// Returns a paged summary list of all tenants.
/// Supports optional search (matches slug or company name) and status filter.
/// Called by the OpsPortal tenant list screen via the API.
/// </summary>
[Permission("Tenant:Read")]
public sealed record ListTenantsQuery(
    string? Search = null,
    string? Status = null) : IQuery<IReadOnlyList<TenantSummaryResponse>>;

public sealed record TenantSummaryResponse(
    Guid Id,
    string CompanyName,
    string Slug,
    string Status,
    DateTimeOffset ProvisionedAt);

internal sealed class ListTenantsQueryHandler(
    ITenantRepository repo) : IQueryHandler<ListTenantsQuery, IReadOnlyList<TenantSummaryResponse>>
{
    public async Task<IReadOnlyList<TenantSummaryResponse>> Handle(
        ListTenantsQuery query,
        CancellationToken ct)
    {
        // Load all — ITenantRepository does not expose filter queries.
        // Filtering is applied in-memory on the read side (CQRS read path).
        // Phase 2: push predicates into a dedicated read-model DbContext query.
        var allActive = await repo.GetAllActiveAsync(ct);

        IEnumerable<Tenant> results = allActive;

        // Status filter — if "All" or null, skip
        if (!string.IsNullOrWhiteSpace(query.Status)
            && query.Status != "All"
            && Enum.TryParse<TenantStatus>(query.Status, ignoreCase: true, out var statusEnum))
        {
            results = results.Where(t => t.Status == statusEnum);
        }

        // Search filter — matches slug or company name (case-insensitive)
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLowerInvariant();
            results = results.Where(t =>
                t.Slug.Value.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                t.CompanyName.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        return results
            .OrderByDescending(t => t.ProvisionedAt)
            .Select(t => new TenantSummaryResponse(
                t.Id.Value,
                t.CompanyName,
                t.Slug.Value,
                t.Status.ToString(),
                t.ProvisionedAt))
            .ToList();
    }
}