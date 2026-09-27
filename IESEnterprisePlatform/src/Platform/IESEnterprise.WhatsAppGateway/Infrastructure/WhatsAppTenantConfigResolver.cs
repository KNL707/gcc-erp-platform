using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.WhatsAppGateway.Domain;

namespace IESEnterprise.WhatsAppGateway.Infrastructure;

/// <summary>
/// Credentials for a tenant/BU WhatsApp number.
/// WabaId is required for message_templates list and template_analytics (TPL-1).
/// Send paths only need PhoneNumberId + AccessToken; analytics/list throw if WabaId missing.
/// </summary>
public sealed record WhatsAppTenantConfig(
    string PhoneNumberId,
    string AccessToken,
    string? WabaId);

/// <summary>
/// Resolves tenant WhatsApp credentials via IKeyVaultService.
///
/// Key convention:
///   BU-scoped:
///     whatsapp--{tenantSlug}--{businessUnitId}--api-token
///     whatsapp--{tenantSlug}--{businessUnitId}--phone-number-id
///     whatsapp--{tenantSlug}--{businessUnitId}--waba-id
///   Tenant-default / legacy:
///     whatsapp--{tenantSlug}--api-token
///     whatsapp--{tenantSlug}--phone-number-id
///     whatsapp--{tenantSlug}--waba-id
///   Reverse map (webhook):
///     whatsapp-phonemap--{phoneNumberId} -&gt; {tenantSlug}|{businessUnitId|default}
///
/// Resolution: BU-scoped first, then tenant-default fallback.
/// </summary>
public sealed class WhatsAppTenantConfigResolver(IKeyVaultService keyVault)
{
    private static string LegacyTokenKey(string tenantSlug) => $"whatsapp--{tenantSlug}--api-token";
    private static string LegacyPhoneKey(string tenantSlug) => $"whatsapp--{tenantSlug}--phone-number-id";
    private static string LegacyWabaKey(string tenantSlug) => $"whatsapp--{tenantSlug}--waba-id";

    private static string BuTokenKey(string tenantSlug, Guid businessUnitId) =>
        $"whatsapp--{tenantSlug}--{businessUnitId:D}--api-token";
    private static string BuPhoneKey(string tenantSlug, Guid businessUnitId) =>
        $"whatsapp--{tenantSlug}--{businessUnitId:D}--phone-number-id";
    private static string BuWabaKey(string tenantSlug, Guid businessUnitId) =>
        $"whatsapp--{tenantSlug}--{businessUnitId:D}--waba-id";

    private static string PhoneMapKey(string phoneNumberId) => $"whatsapp-phonemap--{phoneNumberId}";

    public async Task<WhatsAppTenantConfig> ResolveAsync(
        string tenantSlug, Guid businessUnitId, CancellationToken ct = default)
    {
        var buToken = await keyVault.GetSecretAsync(BuTokenKey(tenantSlug, businessUnitId), ct);
        var buPhone = await keyVault.GetSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), ct);

        if (!string.IsNullOrWhiteSpace(buToken) && !string.IsNullOrWhiteSpace(buPhone))
        {
            var buWaba = await keyVault.GetSecretAsync(BuWabaKey(tenantSlug, businessUnitId), ct);
            return new WhatsAppTenantConfig(buPhone, buToken, NullIfWhiteSpace(buWaba));
        }

        var defaultToken = await keyVault.GetSecretAsync(LegacyTokenKey(tenantSlug), ct);
        var defaultPhone = await keyVault.GetSecretAsync(LegacyPhoneKey(tenantSlug), ct);

        if (!string.IsNullOrWhiteSpace(defaultToken) && !string.IsNullOrWhiteSpace(defaultPhone))
        {
            var defaultWaba = await keyVault.GetSecretAsync(LegacyWabaKey(tenantSlug), ct);
            return new WhatsAppTenantConfig(defaultPhone, defaultToken, NullIfWhiteSpace(defaultWaba));
        }

        throw new WhatsAppTenantNotConfiguredException(tenantSlug, businessUnitId);
    }

    /// <summary>
    /// Same as ResolveAsync but requires a non-empty WABA ID (list/analytics paths).
    /// </summary>
    public async Task<WhatsAppTenantConfig> ResolveWithWabaAsync(
        string tenantSlug, Guid businessUnitId, CancellationToken ct = default)
    {
        var config = await ResolveAsync(tenantSlug, businessUnitId, ct);
        if (string.IsNullOrWhiteSpace(config.WabaId))
        {
            throw new WhatsAppGatewayException(
                $"Tenant '{tenantSlug}' (BU '{businessUnitId}') has phone/token configured but no WABA ID. " +
                "Set secret whatsapp--{{slug}}[--{{buId}}]--waba-id before listing templates or loading analytics.");
        }

        return config;
    }

    public async Task<(string TenantSlug, Guid? BusinessUnitId)?> ResolveTenantByPhoneNumberIdAsync(
        string phoneNumberId, CancellationToken ct = default)
    {
        var raw = await keyVault.GetSecretAsync(PhoneMapKey(phoneNumberId), ct);
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var parts = raw.Split('|', 2);
        var tenantSlug = parts[0];
        Guid? businessUnitId = parts.Length > 1 && Guid.TryParse(parts[1], out var parsed)
            ? parsed
            : null;

        return (tenantSlug, businessUnitId);
    }

    public async Task SetBusinessUnitConfigAsync(
        string tenantSlug,
        Guid businessUnitId,
        string phoneNumberId,
        string accessToken,
        string? wabaId = null,
        CancellationToken ct = default)
    {
        await keyVault.SetSecretAsync(BuTokenKey(tenantSlug, businessUnitId), accessToken, ct);
        await keyVault.SetSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), phoneNumberId, ct);
        if (!string.IsNullOrWhiteSpace(wabaId))
            await keyVault.SetSecretAsync(BuWabaKey(tenantSlug, businessUnitId), wabaId, ct);
        await keyVault.SetSecretAsync(PhoneMapKey(phoneNumberId), $"{tenantSlug}|{businessUnitId:D}", ct);
    }

    public async Task SetTenantDefaultConfigAsync(
        string tenantSlug,
        string phoneNumberId,
        string accessToken,
        string? wabaId = null,
        CancellationToken ct = default)
    {
        await keyVault.SetSecretAsync(LegacyTokenKey(tenantSlug), accessToken, ct);
        await keyVault.SetSecretAsync(LegacyPhoneKey(tenantSlug), phoneNumberId, ct);
        if (!string.IsNullOrWhiteSpace(wabaId))
            await keyVault.SetSecretAsync(LegacyWabaKey(tenantSlug), wabaId, ct);
        await keyVault.SetSecretAsync(PhoneMapKey(phoneNumberId), $"{tenantSlug}|default", ct);
    }

    public async Task RemoveBusinessUnitConfigAsync(
        string tenantSlug, Guid businessUnitId, CancellationToken ct = default)
    {
        var phoneNumberId = await keyVault.GetSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), ct);

        await keyVault.DeleteSecretAsync(BuTokenKey(tenantSlug, businessUnitId), ct);
        await keyVault.DeleteSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), ct);
        await keyVault.DeleteSecretAsync(BuWabaKey(tenantSlug, businessUnitId), ct);

        if (!string.IsNullOrWhiteSpace(phoneNumberId))
            await keyVault.DeleteSecretAsync(PhoneMapKey(phoneNumberId), ct);
    }

    public async Task RemoveTenantDefaultConfigAsync(string tenantSlug, CancellationToken ct = default)
    {
        var phoneNumberId = await keyVault.GetSecretAsync(LegacyPhoneKey(tenantSlug), ct);

        await keyVault.DeleteSecretAsync(LegacyTokenKey(tenantSlug), ct);
        await keyVault.DeleteSecretAsync(LegacyPhoneKey(tenantSlug), ct);
        await keyVault.DeleteSecretAsync(LegacyWabaKey(tenantSlug), ct);

        if (!string.IsNullOrWhiteSpace(phoneNumberId))
            await keyVault.DeleteSecretAsync(PhoneMapKey(phoneNumberId), ct);
    }

    public async Task<IReadOnlyList<(Guid? BusinessUnitId, string PhoneNumberId, string? WabaId)>> ListConfiguredNumbersAsync(
        string tenantSlug, CancellationToken ct = default)
    {
        var results = new List<(Guid? BusinessUnitId, string PhoneNumberId, string? WabaId)>();

        var buPrefix = $"whatsapp--{tenantSlug}--";
        var buKeys = await keyVault.ListKeysByPrefixAsync(buPrefix, ct);

        foreach (var key in buKeys.Where(k => k.EndsWith("--phone-number-id", StringComparison.Ordinal)))
        {
            var middle = key[buPrefix.Length..^"--phone-number-id".Length];
            if (!Guid.TryParse(middle, out var businessUnitId))
                continue;

            var phoneNumberId = await keyVault.GetSecretAsync(key, ct);
            if (string.IsNullOrWhiteSpace(phoneNumberId))
                continue;

            var waba = await keyVault.GetSecretAsync(BuWabaKey(tenantSlug, businessUnitId), ct);
            results.Add((businessUnitId, phoneNumberId, NullIfWhiteSpace(waba)));
        }

        var defaultPhone = await keyVault.GetSecretAsync(LegacyPhoneKey(tenantSlug), ct);
        if (!string.IsNullOrWhiteSpace(defaultPhone))
        {
            var defaultWaba = await keyVault.GetSecretAsync(LegacyWabaKey(tenantSlug), ct);
            results.Add((null, defaultPhone, NullIfWhiteSpace(defaultWaba)));
        }

        return results;
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
