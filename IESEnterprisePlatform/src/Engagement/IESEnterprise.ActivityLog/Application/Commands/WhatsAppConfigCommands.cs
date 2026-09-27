using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Commands;

// RELOCATED (this session) — originally placed in
// IESEnterprise.Platform.Provisioning.Application.Commands, which caused a
// hard NU1108 project-reference cycle: IESEnterprise.WhatsAppGateway
// already depends on IESEnterprise.Platform.Provisioning (for
// IKeyVaultService — an existing, working dependency, not something to
// touch), so adding Provisioning -> WhatsAppGateway on top of that created
// a direct two-project cycle, which fanned out into every other project
// that transitively depends on either one (confirmed by the build log —
// ActivityLog, AuditLog, OpsPortal, AiOrchestration, CampaignManagement all
// showed the same root cycle through their own dependency chains).
//
// Moved here instead — same project as WhatsAppActivityCommands.cs, which
// ALREADY depends on WhatsAppGateway directly and resolves tenants via
// IESEnterprise.Platform.Multitenancy.ITenantStore rather than
// Provisioning's ITenantRepository. That sidesteps the cycle entirely (no
// new project reference needed) and ALSO fixes a second bug the Provisioning
// version had: Provisioning's own Tenant aggregate exposes Slug as a
// TenantSlug value object, not a plain string, which doesn't match
// WhatsAppTenantConfigResolver's string-typed parameters (CS1503,
// confirmed in the build log) — ITenantStore's tenant model exposes Slug as
// a plain string instead, matching what SendWhatsAppMessageHandler already
// does successfully in this same file/project.
//
// PERMISSION: reuses "Settings:ManageIntegrations", matching
// WhatsAppSettings.razor's own client-side check. [Permission] is already
// proven cross-cutting/project-agnostic — SendWhatsAppMessageCommand uses
// it from this same project with "Activity:Create".
//
// NOT IBusinessUnitScoped — same reasoning as before this move:
// BusinessUnitId is nullable (null = tenant-wide default, not a specific
// BU), so forcing IBusinessUnitScoped.BusinessUnitId to a non-null Guid
// would be wrong here. Flagged, not silently assumed either way.
//
// Per rule 5.14 (same note WhatsAppActivityCommands.cs already carries):
// belongs folded into wherever this project's other config-ish commands
// live, kept separate here only because that file's real contents weren't
// available to merge into blind.

[Permission("Settings:ManageIntegrations")]
public sealed record SaveWhatsAppConfigCommand(
    Guid TenantId,
    Guid? BusinessUnitId,
    string ApiToken,
    string PhoneNumberId) : IRequest;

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

        if (command.BusinessUnitId is { } businessUnitId)
        {
            await configResolver.SetBusinessUnitConfigAsync(
                tenant.Slug, businessUnitId, command.PhoneNumberId, command.ApiToken, command.PhoneNumberId, ct);
        }
        else
        {
            await configResolver.SetTenantDefaultConfigAsync(
                tenant.Slug, command.PhoneNumberId, command.ApiToken, command.PhoneNumberId, ct);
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