using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Application.Queries;

/// <summary>
/// Session 5 — returns a Tenant's full ExternalIdentityProvider configuration,
/// INCLUDING the resolved client secret. Unlike GetTenantSsoConfigQuery (which
/// backs the public /account/login/identify step and never carries a secret),
/// this query is called exactly once, from TenantAwareClientService, at the
/// moment OpenIddict needs to build the actual challenge to the external IdP.
///
/// SECRET HANDLING (Phase 1, matches the flagged assumption from Session 5):
/// ClientSecretRef.Value is treated as the literal secret. Session 8's
/// IKeyVaultService/NullKeyVaultService is expected to sit in FRONT of this
/// read later — this query's return shape (a resolved string secret) should
/// still be correct once that lands; only the resolution mechanism changes.
/// </summary>
public sealed record GetTenantExternalIdentityProviderQuery(Guid TenantId)
    : IQuery<ResolvedExternalIdentityProviderDto?>;

public sealed record ResolvedExternalIdentityProviderDto(
    string MetadataUrl,
    string ClientId,
    string ClientSecret);

internal sealed class GetTenantExternalIdentityProviderHandler(ITenantRepository tenantRepository)
    : IQueryHandler<GetTenantExternalIdentityProviderQuery, ResolvedExternalIdentityProviderDto?>
{
    public async Task<ResolvedExternalIdentityProviderDto?> Handle(
        GetTenantExternalIdentityProviderQuery query, CancellationToken cancellationToken)
    {
        var tenant = await tenantRepository.FindByIdAsync(
            new TenantId(query.TenantId), cancellationToken);

        var idp = tenant?.ExternalIdentityProvider;
        if (idp is null)
            return null;

        return new ResolvedExternalIdentityProviderDto(
            idp.MetadataUrl,
            idp.ClientId,
            idp.ClientSecretRef.Value);
    }
}