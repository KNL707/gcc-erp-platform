namespace IESEnterprise.Platform.Provisioning.Application.Ports;

/// <summary>
/// Provisions a dedicated SQL Server database for an Isolated-tier tenant.
/// Does NOT run migrations — schema creation remains TenantMigrationOrchestrator's
/// responsibility, invoked later in the provisioning pipeline (see TenantProvisioningStartedConsumer).
/// </summary>
public interface IIsolatedDatabaseProvisioner
{
    /// <summary>
    /// Ensures a dedicated database exists for the given tenant slug and returns
    /// its connection string. Idempotent: if the database already exists
    /// (e.g. on MassTransit redelivery), this must NOT fail or attempt to
    /// recreate it — it returns the existing connection string instead.
    /// </summary>
    /// <param name="tenantSlug">The tenant's slug (lowercase, hyphenated). Used to derive the database name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A connection string pointing at the tenant's dedicated database.</returns>
    Task<string> ProvisionDatabaseAsync(string tenantSlug, CancellationToken ct);
}