using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Commands;

/// <summary>
/// Replaces the temporary anonymous /api/admin/whatsapp-config endpoint.
/// Same underlying mechanism (IKeyVaultService, "whatsapp--{slug}--..."
/// key convention) — the difference is this goes through the standard
/// ICommand/MediatR pattern every other write in this codebase uses,
/// mirrors SaveDocumentNumberingConfigCommand's existing precedent for
/// "save a tenant-level settings blob," and resolves the tenant's SLUG
/// server-side from TenantId via ITenantStore — the caller only ever
/// supplies TenantId (a Guid), matching how every other tenant-scoped
/// command in this codebase already takes TenantId, never a slug string
/// directly from client input.
///
/// UNCONFIRMED — [Permission] and ICommand's exact namespace were never
/// verified against a real command file in this codebase (flagged
/// repeatedly throughout this session, still not resolved). Inferred
/// from extensive but indirect exposure to this project's conventions.
/// </summary>
[Permission("Settings:ManageIntegrations")]
public sealed record SaveWhatsAppTenantConfigCommand(
    Guid TenantId, string ApiToken, string PhoneNumberId) : ICommand;

internal sealed class SaveWhatsAppTenantConfigHandler(
    IKeyVaultService keyVault, ITenantStore tenantStore) : IRequestHandler<SaveWhatsAppTenantConfigCommand, Unit>
{
    public async Task<Unit> Handle(SaveWhatsAppTenantConfigCommand command, CancellationToken ct)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(command.TenantId), ct)
            ?? throw new InvalidOperationException($"Tenant '{command.TenantId}' could not be resolved.");

        await keyVault.SetSecretAsync($"whatsapp--{tenant.Slug}--api-token", command.ApiToken, ct);
        await keyVault.SetSecretAsync($"whatsapp--{tenant.Slug}--phone-number-id", command.PhoneNumberId, ct);

        return Unit.Value;
    }
}

/// <summary>
/// Deliberately NEVER returns the ApiToken once saved — same principle as
/// a password field. The UI only ever needs to know "is this configured"
/// and, for the admin's own confirmation, the (non-secret) PhoneNumberId
/// they entered. If the admin needs to change the token, they re-enter a
/// new one — they never read the old one back.
/// </summary>
public sealed record GetWhatsAppTenantConfigQuery(Guid TenantId) : IQuery<WhatsAppTenantConfigStatusResponse>;

public sealed record WhatsAppTenantConfigStatusResponse(bool IsConfigured, string? PhoneNumberId);

internal sealed class GetWhatsAppTenantConfigHandler(
    IKeyVaultService keyVault, ITenantStore tenantStore)
    : IRequestHandler<GetWhatsAppTenantConfigQuery, WhatsAppTenantConfigStatusResponse>
{
    public async Task<WhatsAppTenantConfigStatusResponse> Handle(
        GetWhatsAppTenantConfigQuery query, CancellationToken ct)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(query.TenantId), ct)
            ?? throw new InvalidOperationException($"Tenant '{query.TenantId}' could not be resolved.");

        var apiToken = await keyVault.GetSecretAsync($"whatsapp--{tenant.Slug}--api-token", ct);
        var phoneNumberId = await keyVault.GetSecretAsync($"whatsapp--{tenant.Slug}--phone-number-id", ct);

        return new WhatsAppTenantConfigStatusResponse(
            IsConfigured: !string.IsNullOrEmpty(apiToken) && !string.IsNullOrEmpty(phoneNumberId),
            PhoneNumberId: phoneNumberId);
    }
}