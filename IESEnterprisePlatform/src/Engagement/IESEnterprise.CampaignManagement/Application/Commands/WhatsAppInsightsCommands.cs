using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Domain.Ports;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using MediatR;

namespace IESEnterprise.CampaignManagement.Application.Commands;

/// <summary>
/// Enables Meta template insights then persists local IsInsightsEnabled = true.
/// Order is mandatory: Meta success first, then local flag — never optimistic.
/// Permission: Settings:ManageIntegrations (activation is admin/settings, not view).
/// </summary>
[Permission("Settings:ManageIntegrations")]
public sealed record EnableWhatsAppTemplateInsightsCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    bool ConsentConfirmed) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class EnableWhatsAppTemplateInsightsHandler(
    ITenantStore tenantStore,
    IWhatsAppProvider provider,
    WhatsAppTenantConfigResolver configResolver,
    WhatsAppTemplateCacheService cache) : IRequestHandler<EnableWhatsAppTemplateInsightsCommand, Unit>
{
    public async Task<Unit> Handle(EnableWhatsAppTemplateInsightsCommand command, CancellationToken ct)
    {
        if (!command.ConsentConfirmed)
            throw new InvalidOperationException(
                "WhatsApp template insights cannot be enabled without explicit tenant consent " +
                "(this change is permanent on Meta's side).");

        var tenant = await tenantStore.FindByIdAsync(new TenantId(command.TenantId), ct)
            ?? throw new InvalidOperationException($"Tenant '{command.TenantId}' could not be resolved.");

        await provider.EnableTemplateInsightsAsync(tenant.Slug, command.BusinessUnitId, ct);
        await configResolver.SetInsightsEnabledFlagAsync(tenant.Slug, enabled: true, ct);
        await cache.InvalidateInsightsFlagAsync(tenant.Slug, ct);

        return Unit.Value;
    }
}