using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

namespace IESEnterprise.Platform.Provisioning.Application.Queries;

/// <summary>
/// Session L4 — ClarionSuite login restyle. Returns a Tenant's full operational
/// Status (including Suspended/Deprovisioned), for the one narrow purpose of
/// letting /account/login/password show a specific, on-brand message instead
/// of a generic "Invalid email or password" when the credentials are correct
/// but the tenant itself is locked out.
///
/// Deliberately NOT permission-gated, matching the existing pattern used by
/// every other pre-auth query in this file set (GetTenantSsoConfigQuery,
/// GetTenantExternalIdentityProviderQuery, FindWorkspacesForEmailQuery) — none
/// of those carry [Permission] either, because there is no authenticated
/// principal yet at the point they're called. See those three files for the
/// established precedent this follows.
///
/// Deliberately reads via ITenantRepository, NOT ITenantStore — ITenantStore
/// is documented to return null for Suspended/Provisioning tenants (see its
/// own doc comments), which is correct for tenant *resolution* (subdomain
/// routing, migration orchestration) but wrong here: this query's entire
/// purpose is to see the status ITenantStore deliberately hides.
///
/// SECURITY NOTE — call-site ordering is load-bearing, not incidental:
/// This must only ever be called AFTER GetLoginContextQuery has already
/// confirmed the submitted password is correct for this tenant/email pair.
/// Calling it before password verification would let an anonymous caller
/// learn a tenant's suspension status from the email field alone — a
/// pre-auth enumeration oracle. Do not move this call earlier in the flow.
/// </summary>
public sealed record GetTenantStatusQuery(Guid TenantId) : IQuery<TenantStatusDto?>;

/// <summary>
/// Deliberately minimal — CompanyName only for a friendlier message
/// ("X has been suspended" vs. a bare status code), Status as a plain string
/// (mirrors GetTenantQuery's existing convention of returning enums as
/// .ToString() across the query boundary rather than leaking the domain
/// enum type into the Presentation/Api layer).
/// </summary>
public sealed record TenantStatusDto(string CompanyName, string Status);

internal sealed class GetTenantStatusHandler(ITenantRepository tenantRepository)
    : IQueryHandler<GetTenantStatusQuery, TenantStatusDto?>
{
    public async Task<TenantStatusDto?> Handle(
        GetTenantStatusQuery query, CancellationToken cancellationToken)
    {
        var tenant = await tenantRepository.FindByIdAsync(
            new IESEnterprise.Platform.Provisioning.Domain.ValueObjects.TenantId(query.TenantId),
            cancellationToken);

        return tenant is null
            ? null
            : new TenantStatusDto(tenant.CompanyName, tenant.Status.ToString());
    }
}