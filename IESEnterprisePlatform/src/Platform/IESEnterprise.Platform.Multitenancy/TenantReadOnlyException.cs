namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Thrown by TenantReadOnlySaveChangesInterceptor when a write is attempted
/// against a Tenant whose Status is Suspended or Readonly. Thrown pre-SaveChanges —
/// no partial write ever reaches the database.
/// </summary>
public sealed class TenantReadOnlyException(Guid tenantId, string tenantSlug)
    : Exception($"Tenant '{tenantSlug}' ({tenantId}) is read-only. Writes are not permitted.")
{
    /// <summary>
    /// The TenantId of the tenant that is read-only. This is the same value as
    /// </summary>
    public Guid TenantId { get; } = tenantId;
    /// <summary>
    /// The TenantSlug of the tenant that is read-only. This is the same value as
    /// </summary>
    public string TenantSlug { get; } = tenantSlug;
}