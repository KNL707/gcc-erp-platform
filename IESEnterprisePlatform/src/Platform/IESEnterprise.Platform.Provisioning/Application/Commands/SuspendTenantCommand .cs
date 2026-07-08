using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using MediatR;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

namespace IESEnterprise.Platform.Provisioning.Application.Commands.SuspendTenant;

/// <summary>
/// Suspends an Active tenant. All user sessions will be revoked.
/// Called by the OpsPortal when a tenant breaches contract terms.
/// </summary>
[Permission("Tenant:Suspend")]
public sealed record SuspendTenantCommand(
    Guid TenantId,
    string Reason) : ICommand;

internal sealed class SuspendTenantHandler(
    ITenantRepository repo) : ICommandHandler<SuspendTenantCommand>
{
    public async Task<Unit> Handle(SuspendTenantCommand cmd, CancellationToken ct)
    {
        var id = new TenantId(cmd.TenantId);
        var tenant = await repo.FindByIdAsync(id, ct)
                     ?? throw new TenantNotFoundException(cmd.TenantId.ToString());

        tenant.Suspend(cmd.Reason);
        await repo.UpdateAsync(tenant, ct);
        return Unit.Value;
    }
}