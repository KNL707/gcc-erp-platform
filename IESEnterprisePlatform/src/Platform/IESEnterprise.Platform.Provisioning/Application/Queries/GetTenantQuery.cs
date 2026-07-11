using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

namespace IESEnterprise.Platform.Provisioning.Application.Queries;

/// <summary>Retrieves a Tenant by its unique identifier.</summary>
[Permission("Tenant:Read")]
public sealed record GetTenantQuery(Guid TenantId) : IQuery<TenantResponse>;

/// <summary>Read-side projection of a Tenant.</summary>
public sealed record TenantResponse(
    Guid TenantId,
    string Slug,
    string CompanyName,
    string OwnerEmail,
    string Tier,
    string Template,
    string Status,
    string ProvisioningStatus,
    IReadOnlyList<string> EnabledModules,
    DateTimeOffset ProvisionedAt);

internal sealed class GetTenantQueryHandler(
    ITenantRepository tenantRepository) : IQueryHandler<GetTenantQuery, TenantResponse>
{
    public async Task<TenantResponse> Handle(
        GetTenantQuery query,
        CancellationToken cancellationToken)
    {
        var id     = new TenantId(query.TenantId);
        var tenant = await tenantRepository.FindByIdAsync(id, cancellationToken)
            ?? throw new TenantNotFoundException(query.TenantId.ToString());

        return new TenantResponse(
            tenant.Id.Value,
            tenant.Slug.Value,
            tenant.CompanyName,
            tenant.OwnerEmail,
            tenant.Tier.ToString(),
            tenant.Template.Code,
            tenant.Status.ToString(),
            tenant.ProvisioningStatus.ToString(),
            tenant.EnabledModules,
            tenant.ProvisionedAt);
    }
}
