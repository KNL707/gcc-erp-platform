using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Domain.Exceptions;

/// <summary>
/// Thrown when a domain operation is attempted on a Tenant
/// that violates a business invariant.
/// </summary>
public sealed class InvalidTenantOperationException : Exception
{
    public TenantId TenantId { get; }

    public InvalidTenantOperationException(TenantId tenantId, string message)
        : base(message)
    {
        TenantId = tenantId;
    }
}

/// <summary>
/// Thrown when an attempt is made to provision a Tenant
/// with a slug that is already in use.
/// </summary>
public sealed class TenantSlugAlreadyExistsException : Exception
{
    public string Slug { get; }

    public TenantSlugAlreadyExistsException(string slug)
        : base($"A Tenant with slug '{slug}' already exists. Slugs must be unique across the platform.")
    {
        Slug = slug;
    }
}

/// <summary>
/// Thrown when a Tenant cannot be found by its identifier or slug.
/// </summary>
public sealed class TenantNotFoundException : Exception
{
    public TenantNotFoundException(string identifier)
        : base($"Tenant '{identifier}' was not found.") { }
}
