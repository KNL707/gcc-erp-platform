using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.WhatsAppGateway.Domain;

namespace IESEnterprise.WhatsAppGateway.Infrastructure;

public sealed record WhatsAppTenantConfig(string PhoneNumberId, string AccessToken);

/// <summary>
/// Resolves a tenant's WhatsApp Business credentials via the EXISTING
/// IKeyVaultService (SqlServerKeyVaultService, confirmed live — Isolated-
/// Tier Provisioning plan P1.5). No new secret-storage mechanism is
/// introduced here — this is a thin key-naming-convention wrapper only.
///
/// Key convention (confirmed against TenantSecret.cs, which has a flat
/// global SecretKey string with no dedicated tenant column — tenant scope
/// is encoded IN the key itself, matching the existing
/// "connstr--{slug}--{context}" pattern used for connection strings):
///
///   "whatsapp--{tenantSlug}--api-token"
///   "whatsapp--{tenantSlug}--phone-number-id"
///
/// Both must be set (via an admin-facing settings screen — not built in
/// this session; WA-1 is gateway-only, the settings UI is a later session)
/// before a tenant can send WhatsApp messages.
/// </summary>
public sealed class WhatsAppTenantConfigResolver(IKeyVaultService keyVault)
{
    public async Task<WhatsAppTenantConfig> ResolveAsync(string tenantSlug, CancellationToken ct = default)
    {
        var accessToken = await keyVault.GetSecretAsync($"whatsapp--{tenantSlug}--api-token", ct);
        var phoneNumberId = await keyVault.GetSecretAsync($"whatsapp--{tenantSlug}--phone-number-id", ct);

        if (string.IsNullOrWhiteSpace(accessToken) || string.IsNullOrWhiteSpace(phoneNumberId))
            throw new WhatsAppTenantNotConfiguredException(tenantSlug);

        return new WhatsAppTenantConfig(phoneNumberId, accessToken);
    }
}