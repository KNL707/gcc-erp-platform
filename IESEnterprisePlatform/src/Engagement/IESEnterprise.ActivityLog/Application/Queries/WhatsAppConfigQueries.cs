using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Queries;

[Permission("Settings:ManageIntegrations")]
public sealed record ListWhatsAppConfigsQuery(Guid TenantId)
    : IRequest<IReadOnlyList<WhatsAppConfigEntryDto>>;

public sealed record WhatsAppConfigEntryDto(
    Guid? BusinessUnitId,
    string? BusinessUnitName,
    bool IsConfigured,
    string? PhoneNumberId,
    string? WabaId = null);

internal sealed class ListWhatsAppConfigsHandler(
    ITenantStore tenantStore,
    WhatsAppTenantConfigResolver configResolver)
    : IRequestHandler<ListWhatsAppConfigsQuery, IReadOnlyList<WhatsAppConfigEntryDto>>
{
    public async Task<IReadOnlyList<WhatsAppConfigEntryDto>> Handle(
        ListWhatsAppConfigsQuery query, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(query.TenantId);
        var tenant = await tenantStore.FindByIdAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException($"Tenant '{query.TenantId}' could not be resolved.");

        var configured = await configResolver.ListConfiguredNumbersAsync(tenant.Slug, cancellationToken);

        return configured
            .Select(c => new WhatsAppConfigEntryDto(
                c.BusinessUnitId, null, IsConfigured: true, c.PhoneNumberId, c.WabaId))
            .ToList();
    }
}
