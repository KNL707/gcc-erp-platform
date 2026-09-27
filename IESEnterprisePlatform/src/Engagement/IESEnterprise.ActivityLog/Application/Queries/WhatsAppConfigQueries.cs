using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Queries;

// THIS FILE SHOULD CONTAIN ONLY WHAT'S BELOW. If your project still shows
// SaveWhatsAppConfigCommand/DeleteWhatsAppConfigCommand/their handlers in
// this file, that's leftover content from a copy/paste mix-up with
// WhatsAppConfigCommands.cs — delete this file entirely and recreate it
// with exactly this content. Those command types belong ONLY in
// WhatsAppConfigCommands.cs.
//
// CORRECTED (this session): originally used IQuery<T>/IQueryHandler<TQuery,
// TResult> — but those were only ever confirmed to exist/be referenceable
// from GetTenantExternalIdentityProviderQuery.cs, which lives in
// IESEnterprise.Platform.Provisioning. This file lives in ActivityLog, and
// I had zero evidence those markers are usable there — the exact same kind
// of unconfirmed cross-project assumption that broke ICommand two rounds
// ago, just not caught here at the same time. Switched to plain
// MediatR.IRequest<T>/IRequestHandler<TRequest,TResponse> instead — the one
// pattern actually proven to work in THIS project, via
// SendWhatsAppMessageCommand in WhatsAppActivityCommands.cs.
//
// RELOCATED (earlier this session) — see WhatsAppConfigCommands.cs's header
// comment for the NU1108 project-cycle / TenantSlug-vs-string reasoning;
// applies identically here.
//
// DELIBERATELY does not resolve BusinessUnitName server-side — the client
// already fetches the full BU list for its picker and joins the name
// itself in WhatsAppSettings.razor's LoadAsync().

[Permission("Settings:ManageIntegrations")]
public sealed record ListWhatsAppConfigsQuery(Guid TenantId)
    : IRequest<IReadOnlyList<WhatsAppConfigEntryDto>>;

// Property names/order deliberately match ApiClient.cs's
// WhatsAppBusinessUnitConfigDto exactly, so System.Text.Json deserializes
// this straight into that client-side type with no mapping code needed.
public sealed record WhatsAppConfigEntryDto(
    Guid? BusinessUnitId,
    string? BusinessUnitName,
    bool IsConfigured,
    string? PhoneNumberId);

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
            .Select(c => new WhatsAppConfigEntryDto(c.BusinessUnitId, null, IsConfigured: true, c.PhoneNumberId))
            .ToList();
    }
}