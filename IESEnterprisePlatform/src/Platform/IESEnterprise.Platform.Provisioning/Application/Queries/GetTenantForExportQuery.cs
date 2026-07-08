using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Queries;

[Permission("Tenant:Export")]
public sealed record GetTenantForExportQuery(Guid TenantId) : IQuery<TenantExportDto?>;

public sealed record TenantExportDto(
    Guid TenantId, string Slug, string CompanyName, string OwnerEmail,
    string Tier, string Status, string ProvisioningStatus,
    DateTimeOffset ProvisionedAt, DateTimeOffset? DeprovisionedAt,
    IReadOnlyList<ComplianceCheckExportDto> ComplianceChecks);

public sealed record ComplianceCheckExportDto(
    string CheckType, string Status, string? Details, DateTimeOffset CheckedAt);

internal sealed class GetTenantForExportHandler(ITenantRepository tenantRepository)
    : IRequestHandler<GetTenantForExportQuery, TenantExportDto?>
{
    public async Task<TenantExportDto?> Handle(GetTenantForExportQuery query, CancellationToken ct)
    {
        var tenant = await tenantRepository.FindByIdAsync(new TenantId(query.TenantId), ct);
        if (tenant is null) return null;

        return new TenantExportDto(
            tenant.Id.Value, tenant.Slug.Value, tenant.CompanyName, tenant.OwnerEmail,
            tenant.Tier.ToString(), tenant.Status.ToString(), tenant.ProvisioningStatus.ToString(),
            tenant.ProvisionedAt, tenant.DeprovisionedAt,
            tenant.ComplianceChecks.Select(c => new ComplianceCheckExportDto(
                c.CheckType.ToString(), c.Status.ToString(), c.Details, c.CheckedAt)).ToList());
    }
}