using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Application.Queries;

/// <summary>
/// Session 6 — returns a Tenant's soft-warn quota fields (MaxUsers,
/// StorageLimitGB) for callers composing a warning at the Presentation layer.
/// Deliberately excludes ApiRateLimitPerMinute — that quota is enforced
/// entirely inside the rate limiter middleware (Api/Program.cs) and never
/// needs to reach a command handler or the UI.
///
/// This is intentionally called from Presentation-layer endpoints (e.g.
/// SecurityEndpoints.cs composing CreateUserCommand + this query), never from
/// inside another bounded context's Application-layer handler — reading
/// Provisioning's Tenant aggregate from within SecurityAndAccess.Application
/// would violate ADR-004 (one DbContext per bounded context, no cross-context
/// data access from within a context's own Application layer).
/// </summary>
public sealed record GetTenantQuotasQuery(Guid TenantId) : IQuery<TenantQuotasDto?>;

public sealed record TenantQuotasDto(
    int? MaxUsers,
    int? StorageLimitGB);

internal sealed class GetTenantQuotasHandler(ITenantRepository tenantRepository)
    : IQueryHandler<GetTenantQuotasQuery, TenantQuotasDto?>
{
    public async Task<TenantQuotasDto?> Handle(
        GetTenantQuotasQuery query, CancellationToken cancellationToken)
    {
        var tenant = await tenantRepository.FindByIdAsync(
            new TenantId(query.TenantId), cancellationToken);

        if (tenant?.Quotas is null)
            return null;

        return new TenantQuotasDto(
            tenant.Quotas.MaxUsers,
            tenant.Quotas.StorageLimitGB);
    }
}