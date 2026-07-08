using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Commands.RejectTenant;

/// <summary>
/// Rejects a PendingApproval Tenant with a reason. PendingApproval -> Rejected.
/// Terminal in Session 3 scope. Called from the OpsPortal Approvals screen.
/// </summary>
[Permission("Tenant:Approve")]
public sealed record RejectTenantCommand(Guid TenantId, string Reason) : ICommand<Unit>;

internal sealed class RejectTenantHandler(
    ITenantRepository tenantRepository) : ICommandHandler<RejectTenantCommand, Unit>
{
    public async Task<Unit> Handle(RejectTenantCommand command, CancellationToken cancellationToken)
    {
        var tenant = await tenantRepository.FindByIdAsync(new TenantId(command.TenantId), cancellationToken)
            ?? throw new TenantNotFoundException(command.TenantId.ToString());

        tenant.Reject(command.Reason);
        await tenantRepository.UpdateAsync(tenant, cancellationToken);

        return Unit.Value;
    }
}