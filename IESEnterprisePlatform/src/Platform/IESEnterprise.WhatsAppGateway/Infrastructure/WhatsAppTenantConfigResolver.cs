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
/// MULTI-NUMBER-PER-TENANT CHANGE (this session): a tenant can now
/// configure a WhatsApp number PER BUSINESS UNIT, not just one number for
/// the whole tenant. Key convention:
///
///   BU-scoped (new):
///     "whatsapp--{tenantSlug}--{businessUnitId}--api-token"
///     "whatsapp--{tenantSlug}--{businessUnitId}--phone-number-id"
///
///   Tenant-default / legacy (unchanged from before this session):
///     "whatsapp--{tenantSlug}--api-token"
///     "whatsapp--{tenantSlug}--phone-number-id"
///
/// RESOLUTION ORDER: BU-scoped config is tried first; if the given BU has
/// no dedicated number configured, this falls back to the tenant-default
/// keys. This is a deliberate choice, not an accident — it means:
///   (a) existing tenants who configured one number before this feature
///       existed keep working with ZERO data migration — their existing
///       keys are exactly the "tenant-default" keys above, untouched.
///   (b) a tenant can adopt per-BU numbers incrementally, BU by BU,
///       without every BU needing an explicit entry on day one.
/// CONFIRM this fallback behavior is what's wanted — the alternative
/// (require every BU to have an explicit number, no fallback) is a one-line
/// change (drop the second GetSecretAsync pair below) if preferred instead.
///
/// WA-3 reverse lookup — the inbound webhook only ever gives us Meta's
/// phone_number_id, never a tenant slug or BU id, so something needs to map
/// phone_number_id -> (tenantSlug, businessUnitId). IKeyVaultService is a
/// plain key-lookup store (confirmed — no enumeration/search-by-value
/// capability), so the reverse map is a SEPARATE key, written at the same
/// time as the forward ones:
///
///   "whatsapp-phonemap--{phoneNumberId}" -> "{tenantSlug}|{businessUnitId}"
///                                        or "{tenantSlug}|default" for a
///                                           tenant-default (non-BU-specific)
///                                           number
///
/// Both directions must be set together (via SetBusinessUnitConfigAsync /
/// SetTenantDefaultConfigAsync below — never call IKeyVaultService directly
/// for WhatsApp keys) or the reverse map falls out of sync with the forward
/// one, same failure mode already documented for the original single-number
/// design.
///
/// LISTING — "list every BU that has a number configured for tenant X"
/// (needed by WhatsAppSettings.razor) is answered by ListConfiguredNumbersAsync
/// below. CORRECTED from an earlier version of this file/spec: the key
/// vault's PUBLIC INTERFACE (IKeyVaultService) has no enumeration method,
/// but its underlying storage (platform.TenantSecrets, confirmed via
/// TenantSecret.cs) has no TenantId column and keys by a plain string
/// SecretKey — meaning it IS directly prefix-queryable at the storage
/// layer. Rather than standing up a second table purely to work around a
/// narrow interface, IKeyVaultService gets two small additive methods
/// (DeleteSecretAsync, ListKeysByPrefixAsync — see method doc comments
/// below) and the key vault remains the SINGLE source of truth for both
/// secrets and "what's configured" — no second store, no drift risk.
/// This project (WhatsAppGateway) still never touches EF Core directly —
/// it only calls through the IKeyVaultService port, same as always; the
/// EF query lives in SqlServerKeyVaultService, in the Provisioning project,
/// where TenantSecrets already lives.
/// </summary>
public sealed class WhatsAppTenantConfigResolver(IKeyVaultService keyVault)
{
    private static string LegacyTokenKey(string tenantSlug) => $"whatsapp--{tenantSlug}--api-token";
    private static string LegacyPhoneKey(string tenantSlug) => $"whatsapp--{tenantSlug}--phone-number-id";

    private static string BuTokenKey(string tenantSlug, Guid businessUnitId) =>
        $"whatsapp--{tenantSlug}--{businessUnitId:D}--api-token";
    private static string BuPhoneKey(string tenantSlug, Guid businessUnitId) =>
        $"whatsapp--{tenantSlug}--{businessUnitId:D}--phone-number-id";

    private static string PhoneMapKey(string phoneNumberId) => $"whatsapp-phonemap--{phoneNumberId}";

    /// <summary>
    /// Resolves credentials for a send on behalf of the given business
    /// unit. Tries the BU's own number first, falls back to the tenant
    /// default. Throws WhatsAppTenantNotConfiguredException only when
    /// NEITHER exists.
    /// </summary>
    public async Task<WhatsAppTenantConfig> ResolveAsync(
        string tenantSlug, Guid businessUnitId, CancellationToken ct = default)
    {
        var buToken = await keyVault.GetSecretAsync(BuTokenKey(tenantSlug, businessUnitId), ct);
        var buPhone = await keyVault.GetSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), ct);

        if (!string.IsNullOrWhiteSpace(buToken) && !string.IsNullOrWhiteSpace(buPhone))
            return new WhatsAppTenantConfig(buPhone, buToken);

        var defaultToken = await keyVault.GetSecretAsync(LegacyTokenKey(tenantSlug), ct);
        var defaultPhone = await keyVault.GetSecretAsync(LegacyPhoneKey(tenantSlug), ct);

        if (!string.IsNullOrWhiteSpace(defaultToken) && !string.IsNullOrWhiteSpace(defaultPhone))
            return new WhatsAppTenantConfig(defaultPhone, defaultToken);

        throw new WhatsAppTenantNotConfiguredException(tenantSlug, businessUnitId);
    }

    /// <summary>
    /// WA-3 reverse lookup, BU-aware. Returns null when the phone_number_id
    /// is unrecognized (expected — e.g. Meta sandbox traffic), same
    /// reasoning as the original design. BusinessUnitId is null when the
    /// matched number is the tenant's default/legacy number rather than a
    /// BU-specific one.
    /// </summary>
    public async Task<(string TenantSlug, Guid? BusinessUnitId)?> ResolveTenantByPhoneNumberIdAsync(
        string phoneNumberId, CancellationToken ct = default)
    {
        var raw = await keyVault.GetSecretAsync(PhoneMapKey(phoneNumberId), ct);
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var parts = raw.Split('|', 2);
        var tenantSlug = parts[0];
        var businessUnitId = parts.Length > 1 && Guid.TryParse(parts[1], out var parsed)
            ? parsed
            : (Guid?)null;

        return (tenantSlug, businessUnitId);
    }

    /// <summary>
    /// Sets (or replaces) the WhatsApp number configured for a SPECIFIC
    /// business unit. Writes both forward keys and the reverse phonemap
    /// entry together, same discipline as the original single-number
    /// SetTenantConfigAsync.
    /// </summary>
    public async Task SetBusinessUnitConfigAsync(
        string tenantSlug, Guid businessUnitId, string phoneNumberId, string accessToken,
        CancellationToken ct = default)
    {
        await keyVault.SetSecretAsync(BuTokenKey(tenantSlug, businessUnitId), accessToken, ct);
        await keyVault.SetSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), phoneNumberId, ct);
        await keyVault.SetSecretAsync(PhoneMapKey(phoneNumberId), $"{tenantSlug}|{businessUnitId:D}", ct);
    }

    /// <summary>
    /// Sets (or replaces) the tenant's default/fallback number — used by
    /// any BU that doesn't have its own dedicated number. This is exactly
    /// the original (pre-this-session) single-number config path; kept
    /// under its own method name so callers are explicit about which one
    /// they mean rather than accidentally overwriting the wrong config
    /// with a mismatched call.
    /// </summary>
    public async Task SetTenantDefaultConfigAsync(
        string tenantSlug, string phoneNumberId, string accessToken, CancellationToken ct = default)
    {
        await keyVault.SetSecretAsync(LegacyTokenKey(tenantSlug), accessToken, ct);
        await keyVault.SetSecretAsync(LegacyPhoneKey(tenantSlug), phoneNumberId, ct);
        await keyVault.SetSecretAsync(PhoneMapKey(phoneNumberId), $"{tenantSlug}|default", ct);
    }

    /// <summary>
    /// Removes a business unit's dedicated number (it falls back to the
    /// tenant default afterward, if one exists). Uses
    /// IKeyVaultService.DeleteSecretAsync — confirmed added to the
    /// interface and both implementations (SqlServerKeyVaultService,
    /// NullKeyVaultService) this session.
    /// </summary>
    public async Task RemoveBusinessUnitConfigAsync(
        string tenantSlug, Guid businessUnitId, CancellationToken ct = default)
    {
        var phoneNumberId = await keyVault.GetSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), ct);

        await keyVault.DeleteSecretAsync(BuTokenKey(tenantSlug, businessUnitId), ct);
        await keyVault.DeleteSecretAsync(BuPhoneKey(tenantSlug, businessUnitId), ct);

        if (!string.IsNullOrWhiteSpace(phoneNumberId))
            await keyVault.DeleteSecretAsync(PhoneMapKey(phoneNumberId), ct);
    }

    /// <summary>
    /// Lists every number currently configured for a tenant — one entry
    /// per Business Unit with its own dedicated number, plus the tenant
    /// default if one exists. This REPLACES the need for a separate
    /// listing table (originally proposed in WhatsAppServerSide.SPEC.md
    /// before TenantSecret.cs confirmed SecretKey has no TenantId column
    /// and is directly prefix-queryable) — the key vault itself is now the
    /// single source of truth for both secrets AND "what's configured",
    /// eliminating the two-stores-can-drift risk entirely.
    ///
    /// REQUIRES IKeyVaultService.ListKeysByPrefixAsync — confirmed added to
    /// the interface and both implementations this session.
    /// CAVEAT: EF Core's translated LIKE does not escape '%'/'_' embedded
    /// in the prefix parameter itself. Not a practical risk here given the
    /// rigid "whatsapp--" prefix structure, but flagged rather than
    /// silently assumed safe — if tenant slugs can ever contain
    /// underscores, revisit with an explicit escape before relying on this
    /// for anything security-sensitive (it currently isn't — this only
    /// lists a tenant's OWN keys, scoped by a prefix that already includes
    /// that tenant's own slug).
    /// </summary>
    public async Task<IReadOnlyList<(Guid? BusinessUnitId, string PhoneNumberId)>> ListConfiguredNumbersAsync(
        string tenantSlug, CancellationToken ct = default)
    {
        var results = new List<(Guid? BusinessUnitId, string PhoneNumberId)>();

        var buPrefix = $"whatsapp--{tenantSlug}--";
        var buKeys = await keyVault.ListKeysByPrefixAsync(buPrefix, ct);

        foreach (var key in buKeys.Where(k => k.EndsWith("--phone-number-id", StringComparison.Ordinal)))
        {
            // Key shape: whatsapp--{tenantSlug}--{businessUnitId}--phone-number-id
            // Strip prefix and suffix, what's left is the BU id segment.
            var middle = key[buPrefix.Length..^"--phone-number-id".Length];
            if (!Guid.TryParse(middle, out var businessUnitId))
                continue; // shouldn't happen given the key format we write, but don't throw on a stray/foreign key

            var phoneNumberId = await keyVault.GetSecretAsync(key, ct);
            if (!string.IsNullOrWhiteSpace(phoneNumberId))
                results.Add((businessUnitId, phoneNumberId));
        }

        var defaultPhone = await keyVault.GetSecretAsync(LegacyPhoneKey(tenantSlug), ct);
        if (!string.IsNullOrWhiteSpace(defaultPhone))
            results.Add((null, defaultPhone));

        return results;
    }

    /// <summary>
    /// Removes the tenant-wide default/fallback number. Any BU that was
    /// relying on it (no dedicated number of its own) becomes unconfigured
    /// until either it gets its own number or a new default is set —
    /// ResolveAsync's exception message already names both the BU and
    /// tenant, so this failure surfaces clearly rather than silently.
    /// Counterpart to SetTenantDefaultConfigAsync above; was flagged as
    /// missing in WhatsAppServerSide.SPEC.md pending DeleteSecretAsync's
    /// existence — that's now confirmed (IKeyVaultService.cs), so this is
    /// no longer blocked.
    /// </summary>
    public async Task RemoveTenantDefaultConfigAsync(string tenantSlug, CancellationToken ct = default)
    {
        var phoneNumberId = await keyVault.GetSecretAsync(LegacyPhoneKey(tenantSlug), ct);

        await keyVault.DeleteSecretAsync(LegacyTokenKey(tenantSlug), ct);
        await keyVault.DeleteSecretAsync(LegacyPhoneKey(tenantSlug), ct);

        if (!string.IsNullOrWhiteSpace(phoneNumberId))
            await keyVault.DeleteSecretAsync(PhoneMapKey(phoneNumberId), ct);
    }
}