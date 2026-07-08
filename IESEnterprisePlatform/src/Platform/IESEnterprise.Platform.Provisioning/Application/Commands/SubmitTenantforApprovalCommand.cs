using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Commands.SubmitTenantForApproval;

/// <summary>
/// Submits a Draft Tenant for approval. Draft -> PendingApproval.
/// Called from the OpsPortal TenantDetail screen's "Submit for Approval" button
/// (Session 3, Option B — create and submit are separate operator actions).
/// </summary>
[Permission("Tenant:Provision")]
public sealed record SubmitTenantForApprovalCommand(Guid TenantId) : ICommand<Unit>;

internal sealed class SubmitTenantForApprovalHandler(
    ITenantRepository tenantRepository) : ICommandHandler<SubmitTenantForApprovalCommand, Unit>
{
    public async Task<Unit> Handle(
        SubmitTenantForApprovalCommand command, CancellationToken cancellationToken)
    {
        var tenant = await tenantRepository.FindByIdAsync(new TenantId(command.TenantId), cancellationToken)
            ?? throw new TenantNotFoundException(command.TenantId.ToString());

        tenant.SubmitForApproval();
        await tenantRepository.UpdateAsync(tenant, cancellationToken);

        return Unit.Value;
    }
}