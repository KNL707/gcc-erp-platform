using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.WhatsAppGateway.Domain;

namespace IESEnterprise.WhatsAppGateway.Infrastructure;

public sealed record WhatsAppTenantConfig(
    string PhoneNumberId,
    string AccessToken,
    string? WabaId);

/// <summary>
/// Resolves tenant WhatsApp credentials via IKeyVaultService.
/// Reverse maps:
///   whatsapp-phonemap--{phoneNumberId} -&gt; {slug}|{buId|default}
///   whatsapp-wabamap--{wabaId} -&gt; {slug}|{buId|default}  (template-status webhooks)
/// Insights: whatsapp--{slug}--insights-enabled = "true"
/// </summary>
public sealed class WhatsAppTenantConfigResolver(IKeyVaultService keyVault)
{
    private static string LegacyTokenKey(string tenantSlug) => $"whatsapp--{tenantSlug}--api-token";
    private static string LegacyPhoneKey(string tenantSlug) => $"whatsapp--{tenantSlug}--phone-number-id";
    private static string LegacyWabaKey(string tenantSlug) => $"whatsapp--{tenantSlug}--waba-id";
    private static string InsightsEnabledKey(string tenantSlug) => $"whatsapp--{tenantSlug}--insights-enabled";

    private static string BuTokenKey(string tenantSlug, Guid businessUnitId) =>
        $"whatsapp--{tenantSlug}--{businessUnitId:D}--api-token";
    private static string BuPhoneKey(string tenantSlug, Guid businessUnitId) =>
        $"whatsapp--{tenantSlug}--{businessUnitId:D}--phone-number-id";
    private static string BuWabaKey(string tenantSlug, Guid businessUnitId) =>
        $"whatsapp--{tenantSlug}--{businessUnitId:D}--waba-id";

    private static string PhoneMapKey(string phoneNumberId) => $"whatsapp-phonemap--{phoneNumberId}";
    private static string WabaMapKey(string wabaId) => $"whatsapp-wabamap--{wabaId}";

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

    public Task<string?> GetInsightsEnabledFlagAsync(string tenantSlug, CancellationToken ct = default) =>
        keyVault.GetSecretAsync(InsightsEnabledKey(tenantSlug), ct);

    public Task SetInsightsEnabledFlagAsync(string tenantSlug, bool enabled, CancellationToken ct = default) =>
        enabled
            ? keyVault.SetSecretAsync(InsightsEnabledKey(tenantSlug), "true", ct)
            : keyVault.DeleteSecretAsync(InsightsEnabledKey(tenantSlug), ct);

    public async Task<(string TenantSlug, Guid? BusinessUnitId)?> ResolveTenantByPhoneNumberIdAsync(
        string phoneNumberId, CancellationToken ct = default)
    {
        var raw = await keyVault.GetSecretAsync(PhoneMapKey(phoneNumberId), ct);
        return ParseMapValue(raw);
    }

    /// <summary>
    /// Reverse lookup for message_template_status_update webhooks (entry.id = WABA id).
    /// Returns a single mapping when present; one WABA is assumed owned by one tenant/BU config.
    /// </summary>
    public async Task<(string TenantSlug, Guid? BusinessUnitId)?> ResolveTenantByWabaIdAsync(
        string wabaId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(wabaId))
            return null;

        var raw = await keyVault.GetSecretAsync(WabaMapKey(wabaId), ct);
        return ParseMapValue(raw);
    }

    /// <summary>Alias used by some webhook drafts — same as ResolveTenantByWabaIdAsync.</summary>
    public Task<(string TenantSlug, Guid? BusinessUnitId)?> ResolveTenantsByWabaIdAsync(
        string wabaId, CancellationToken ct = default) =>
        ResolveTenantByWabaIdAsync(wabaId, ct);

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
        {
            await keyVault.SetSecretAsync(BuWabaKey(tenantSlug, businessUnitId), wabaId, ct);
            await keyVault.SetSecretAsync(WabaMapKey(wabaId), $"{tenantSlug}|{businessUnitId:D}", ct);
        }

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
        {
            await keyVault.SetSecretAsync(LegacyWabaKey(tenantSlug), wabaId, ct);
            await keyVault.SetSecretAsync(WabaMapKey(wabaId), $"{tenantSlug}|default", ct);
        }

        await keyVault.SetSecretAsync(PhoneMapKey(phoneNumberId), $"{tenantSlug}|default", ct);
    }

    public async Task RemoveBusinessUnitConfigAsync(
        string tenantSlug, Guid businessUnitId, CancellationToken ct = default)
    {
        var phoneNumberId = await keyVault.GetSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), ct);
        var wabaId = await keyVault.GetSecretAsync(BuWabaKey(tenantSlug, businessUnitId), ct);

        await keyVault.DeleteSecretAsync(BuTokenKey(tenantSlug, businessUnitId), ct);
        await keyVault.DeleteSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), ct);
        await keyVault.DeleteSecretAsync(BuWabaKey(tenantSlug, businessUnitId), ct);

        if (!string.IsNullOrWhiteSpace(phoneNumberId))
            await keyVault.DeleteSecretAsync(PhoneMapKey(phoneNumberId), ct);
        if (!string.IsNullOrWhiteSpace(wabaId))
            await keyVault.DeleteSecretAsync(WabaMapKey(wabaId), ct);
    }

    public async Task RemoveTenantDefaultConfigAsync(string tenantSlug, CancellationToken ct = default)
    {
        var phoneNumberId = await keyVault.GetSecretAsync(LegacyPhoneKey(tenantSlug), ct);
        var wabaId = await keyVault.GetSecretAsync(LegacyWabaKey(tenantSlug), ct);

        await keyVault.DeleteSecretAsync(LegacyTokenKey(tenantSlug), ct);
        await keyVault.DeleteSecretAsync(LegacyPhoneKey(tenantSlug), ct);
        await keyVault.DeleteSecretAsync(LegacyWabaKey(tenantSlug), ct);

        if (!string.IsNullOrWhiteSpace(phoneNumberId))
            await keyVault.DeleteSecretAsync(PhoneMapKey(phoneNumberId), ct);
        if (!string.IsNullOrWhiteSpace(wabaId))
            await keyVault.DeleteSecretAsync(WabaMapKey(wabaId), ct);
    }

    public async Task<IReadOnlyList<(Guid? BusinessUnitId, string PhoneNumberId, string? WabaId)>> ListConfiguredNumbersAsync(
        string tenantSlug, CancellationToken ct = default)
    {
        var results = new List<(Guid? BusinessUnitId, string PhoneNumberId, string? WabaId)>();

        var buPrefix = $"whatsapp--{tenantSlug}--";
        var buKeys = await keyVault.ListKeysByPrefixAsync(buPrefix, ct);

        // BU keys: whatsapp--{slug}--{guid}--phone-number-id
        // Tenant default: whatsapp--{slug}--phone-number-id  (handled separately below)
        // Parsing the default key with the BU range used to yield Substring length -2.
        const string phoneSuffix = "--phone-number-id";
        foreach (var key in buKeys.Where(k => k.EndsWith(phoneSuffix, StringComparison.Ordinal)))
        {
            if (key.Length <= buPrefix.Length)
                continue;

            var withoutPrefix = key[buPrefix.Length..];

            // Default form has no GUID segment — withoutPrefix is exactly "phone-number-id".
            if (!withoutPrefix.EndsWith(phoneSuffix, StringComparison.Ordinal))
                continue;

            var middle = withoutPrefix[..^phoneSuffix.Length];
            if (string.IsNullOrEmpty(middle) || !Guid.TryParse(middle, out var businessUnitId))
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

    private static (string TenantSlug, Guid? BusinessUnitId)? ParseMapValue(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var parts = raw.Split('|', 2);
        var tenantSlug = parts[0];
        Guid? businessUnitId = parts.Length > 1 && Guid.TryParse(parts[1], out var parsed)
            ? parsed
            : null;

        return (tenantSlug, businessUnitId);
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
