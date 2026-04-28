namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Thrown when ITenantConnectionResolver cannot find a connection string
/// for the requested tenant and context combination.
///
/// This is an infrastructure exception — it indicates a provisioning
/// or configuration error, not a domain rule violation.
/// It should never be caught and swallowed — it requires immediate ops attention.
/// </summary>
public sealed class TenantConnectionNotFoundException : Exception
{
    /// <summary>The slug of the tenant for which resolution failed.</summary>
    public string TenantSlug { get; }

    /// <summary>The context short name for which resolution failed.</summary>
    public string ContextName { get; }

    /// <summary>Initialises the exception.</summary>
    public TenantConnectionNotFoundException(
        string tenantSlug,
        string contextName,
        string message)
        : base(message)
    {
        TenantSlug  = tenantSlug;
        ContextName = contextName;
    }

    /// <summary>Initialises the exception with an inner exception.</summary>
    public TenantConnectionNotFoundException(
        string tenantSlug,
        string contextName,
        string message,
        Exception innerException)
        : base(message, innerException)
    {
        TenantSlug  = tenantSlug;
        ContextName = contextName;
    }
}
