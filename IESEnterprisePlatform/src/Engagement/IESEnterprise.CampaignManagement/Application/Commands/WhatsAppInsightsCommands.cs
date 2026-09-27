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
    Guid BusinessUnitId) : IRequest;

internal sealed class EnableWhatsAppTemplateInsightsHandler(
    ITenantStore tenantStore,
    IWhatsAppProvider provider,
    WhatsAppTenantConfigResolver configResolver,
    WhatsAppTemplateCacheService cache) : IRequestHandler<EnableWhatsAppTemplateInsightsCommand>
{
    public async Task Handle(EnableWhatsAppTemplateInsightsCommand command, CancellationToken ct)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(command.TenantId), ct)
            ?? throw new InvalidOperationException($"Tenant '{command.TenantId}' could not be resolved.");

        // 1) Meta — irreversible
        await provider.EnableTemplateInsightsAsync(tenant.Slug, command.BusinessUnitId, ct);

        // 2) Local flag only after Meta confirms
        await configResolver.SetInsightsEnabledFlagAsync(tenant.Slug, enabled: true, ct);

        // 3) Drop any cached "not enabled" status
        await cache.InvalidateInsightsFlagAsync(tenant.Slug, ct);
    }
}
