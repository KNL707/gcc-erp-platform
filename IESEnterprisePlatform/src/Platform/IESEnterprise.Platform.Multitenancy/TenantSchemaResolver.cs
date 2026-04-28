namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Default implementation of ITenantSchemaResolver.
/// Resolves SQL Server schema names from ContextRegistry.
///
/// In the Silo model, every tenant database uses the same schema names.
/// The schema name is purely a function of the context short name —
/// not the tenant identity — because each Silo tenant has their own database.
/// </summary>
public sealed class TenantSchemaResolver : ITenantSchemaResolver
{
    /// <inheritdoc />
    public string Resolve(string contextShortName) =>
        ContextRegistry.GetSchema(contextShortName);
}
