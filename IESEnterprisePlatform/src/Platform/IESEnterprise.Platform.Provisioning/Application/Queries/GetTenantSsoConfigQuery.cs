using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

namespace IESEnterprise.Platform.Provisioning.Application.Queries;

/// <summary>
/// Session 5 — returns a Tenant's ExternalIdentityProvider configuration, if any,
/// for the login page's OIDC-vs-local decision. Returns null when the tenant has
/// no SSO configured — the caller falls back to local SHA256 login unchanged.
/// </summary>
public sealed record GetTenantSsoConfigQuery(Guid TenantId) : IQuery<TenantSsoConfigDto?>;

/// <summary>
/// Deliberately excludes ClientSecretRef — the login page's identify step never
/// needs the secret, only enough to know SSO is active and where to send the
/// eventual challenge.
/// </summary>
public sealed record TenantSsoConfigDto(
    string MetadataUrl,
    string ClientId);

internal sealed class GetTenantSsoConfigHandler(ITenantRepository tenantRepository)
    : IQueryHandler<GetTenantSsoConfigQuery, TenantSsoConfigDto?>
{
    public async Task<TenantSsoConfigDto?> Handle(
        GetTenantSsoConfigQuery query, CancellationToken cancellationToken)
    {
        var tid = new IESEnterprise.Platform.Provisioning.Domain.ValueObjects.TenantId(query.TenantId);

        var tenant = await tenantRepository.FindByIdAsync(
            tid, cancellationToken);

        if (tenant?.ExternalIdentityProvider is null)
            return null;

        return new TenantSsoConfigDto(
            tenant.ExternalIdentityProvider.MetadataUrl,
            tenant.ExternalIdentityProvider.ClientId);
    }
}