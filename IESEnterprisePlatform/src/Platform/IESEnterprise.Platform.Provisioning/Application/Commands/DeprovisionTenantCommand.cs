using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Commands;

[Permission("Tenant:Deprovision")]
public sealed record DeprovisionTenantCommand(Guid TenantId, string Reason) : ICommand;

internal sealed class DeprovisionTenantHandler(ITenantRepository tenantRepository)
    : IRequestHandler<DeprovisionTenantCommand, Unit>
{
    public async Task<Unit> Handle(DeprovisionTenantCommand command, CancellationToken ct)
    {
        var tenant = await tenantRepository.FindByIdAsync(new TenantId(command.TenantId), ct)
                                ?? throw new TenantNotFoundException($"Tenant '{command.TenantId}' was not found.");
        tenant.Deprovision(command.Reason);
        await tenantRepository.UpdateAsync(tenant, ct);

        return Unit.Value;
    }
}