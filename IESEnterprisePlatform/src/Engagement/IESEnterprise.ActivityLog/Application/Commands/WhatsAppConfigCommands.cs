using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Commands;

[Permission("Settings:ManageIntegrations")]
public sealed record SaveWhatsAppConfigCommand(
    Guid TenantId,
    Guid? BusinessUnitId,
    string ApiToken,
    string PhoneNumberId,
    string? WabaId = null) : IRequest;

[Permission("Settings:ManageIntegrations")]
public sealed record DeleteWhatsAppConfigCommand(
    Guid TenantId,
    Guid? BusinessUnitId) : IRequest;

internal sealed class SaveWhatsAppConfigHandler(
    ITenantStore tenantStore,
    WhatsAppTenantConfigResolver configResolver) : IRequestHandler<SaveWhatsAppConfigCommand>
{
    public async Task Handle(SaveWhatsAppConfigCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var tenant = await tenantStore.FindByIdAsync(tenantId, ct)
            ?? throw new InvalidOperationException($"Tenant '{command.TenantId}' could not be resolved.");

        // WabaId is required for templates/analytics; may be null only for send-only setups.
        if (command.BusinessUnitId is { } businessUnitId)
        {
            await configResolver.SetBusinessUnitConfigAsync(
                tenant.Slug, businessUnitId, command.PhoneNumberId, command.ApiToken, command.WabaId, ct);
        }
        else
        {
            await configResolver.SetTenantDefaultConfigAsync(
                tenant.Slug, command.PhoneNumberId, command.ApiToken, command.WabaId, ct);
        }
    }
}

internal sealed class DeleteWhatsAppConfigHandler(
    ITenantStore tenantStore,
    WhatsAppTenantConfigResolver configResolver) : IRequestHandler<DeleteWhatsAppConfigCommand>
{
    public async Task Handle(DeleteWhatsAppConfigCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var tenant = await tenantStore.FindByIdAsync(tenantId, ct)
            ?? throw new InvalidOperationException($"Tenant '{command.TenantId}' could not be resolved.");

        if (command.BusinessUnitId is { } businessUnitId)
        {
            await configResolver.RemoveBusinessUnitConfigAsync(tenant.Slug, businessUnitId, ct);
        }
        else
        {
            await configResolver.RemoveTenantDefaultConfigAsync(tenant.Slug, ct);
        }
    }
}
