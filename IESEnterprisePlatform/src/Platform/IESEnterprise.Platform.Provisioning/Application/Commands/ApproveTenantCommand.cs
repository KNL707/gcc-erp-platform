using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Commands.ApproveTenant;

/// <summary>
/// Approves a PendingApproval Tenant. PendingApproval -> Approved.
/// Publishing TenantApproved (via the outbox) kicks off TenantApprovedConsumer,
/// which begins provisioning. Called from the OpsPortal Approvals screen.
/// </summary>
[Permission("Tenant:Approve")]
public sealed record ApproveTenantCommand(Guid TenantId) : ICommand<Unit>;

internal sealed class ApproveTenantHandler(
    ITenantRepository tenantRepository) : ICommandHandler<ApproveTenantCommand, Unit>
{
    public async Task<Unit> Handle(ApproveTenantCommand command, CancellationToken cancellationToken)
    {
        var tenant = await tenantRepository.FindByIdAsync(new TenantId(command.TenantId), cancellationToken)
            ?? throw new TenantNotFoundException(command.TenantId.ToString());

        tenant.Approve();
        await tenantRepository.UpdateAsync(tenant, cancellationToken);

        return Unit.Value;
    }
}

