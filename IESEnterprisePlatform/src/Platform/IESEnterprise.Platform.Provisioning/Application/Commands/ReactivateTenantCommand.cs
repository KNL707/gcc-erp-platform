using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using MediatR;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

namespace IESEnterprise.Platform.Provisioning.Application.Commands.ReactivateTenant;

/// <summary>
/// Reactivates a Suspended tenant.
/// Called by the OpsPortal when a tenant's account is reinstated.
/// </summary>
[Permission("Tenant:Reactivate")]
public sealed record ReactivateTenantCommand(Guid TenantId) : ICommand;

internal sealed class ReactivateTenantHandler(
    ITenantRepository repo) : ICommandHandler<ReactivateTenantCommand>
{
    public async Task<Unit> Handle(ReactivateTenantCommand cmd, CancellationToken ct)
    {
        var id = new TenantId(cmd.TenantId);
        var tenant = await repo.FindByIdAsync(id, ct)
                     ?? throw new TenantNotFoundException(cmd.TenantId.ToString());

        tenant.Reactivate();
        await repo.UpdateAsync(tenant, ct);
        return Unit.Value;
    }
}