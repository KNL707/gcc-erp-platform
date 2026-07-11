namespace IESEnterprise.Platform.Provisioning.Domain.ReadModels;

/// <summary>
/// Central cross-tenant directory entry — email + slug only, NEVER passwords,
/// NEVER full user records. Read-model only (same idiom as SalesPipelineEntry) —
/// no domain events, created/updated exclusively by UserCreatedDirectoryConsumer.
/// </summary>
public sealed class TenantUserDirectoryEntry
{
    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public Guid TenantId { get; private set; }
    public string TenantSlug { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    private TenantUserDirectoryEntry() { } // EF

    public static TenantUserDirectoryEntry Create(string email, Guid tenantId, string tenantSlug) =>
        new()
        {
            Id = Guid.NewGuid(),
            Email = email.Trim().ToLowerInvariant(),
            TenantId = tenantId,
            TenantSlug = tenantSlug,
            CreatedAt = DateTimeOffset.UtcNow
        };
}