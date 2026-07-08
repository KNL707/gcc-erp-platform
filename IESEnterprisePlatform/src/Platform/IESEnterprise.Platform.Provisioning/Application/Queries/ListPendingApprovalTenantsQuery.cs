using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Queries.ListPendingApprovalTenants;

/// <summary>
/// Lists all Tenants currently PendingApproval, with their recorded compliance
/// checks, for the OpsPortal Approvals screen.
///
/// NOTE: implements IRequestHandler directly rather than a possible
/// IQueryHandler&lt;,&gt; wrapper — CreateTenantCommand.cs confirms Provisioning
/// uses ICommandHandler&lt;,&gt; for commands, but no query handler in this project
/// was available to confirm whether an equivalent IQueryHandler exists. If it
/// does, swap this to match for consistency.
/// </summary>
[Permission("Tenant:Approve")]
public sealed record ListPendingApprovalTenantsQuery : IQuery<IReadOnlyList<PendingApprovalTenantDto>>;

public sealed record PendingApprovalTenantDto(
    Guid TenantId,
    string Slug,
    string CompanyName,
    string OwnerEmail,
    DateTimeOffset ProvisionedAt,
    IReadOnlyList<ComplianceCheckDto> ComplianceChecks);

public sealed record ComplianceCheckDto(
    Guid Id,
    string CheckType,
    string Status,
    string? Details,
    DateTimeOffset CheckedAt);

internal sealed class ListPendingApprovalTenantsHandler(
    ITenantRepository tenantRepository)
    : IRequestHandler<ListPendingApprovalTenantsQuery, IReadOnlyList<PendingApprovalTenantDto>>
{
    public async Task<IReadOnlyList<PendingApprovalTenantDto>> Handle(
        ListPendingApprovalTenantsQuery request, CancellationToken cancellationToken)
    {
        var tenants = await tenantRepository.GetByProvisioningStatusAsync(
            ProvisioningStatus.PendingApproval, cancellationToken);

        return tenants.Select(t => new PendingApprovalTenantDto(
            t.Id.Value,
            t.Slug.Value,
            t.CompanyName,
            t.OwnerEmail,
            t.ProvisionedAt,
            t.ComplianceChecks.Select(cc => new ComplianceCheckDto(
                cc.Id,
                cc.CheckType.ToString(),
                cc.Status.ToString(),
                cc.Details,
                cc.CheckedAt)).ToList())).ToList();
    }
}