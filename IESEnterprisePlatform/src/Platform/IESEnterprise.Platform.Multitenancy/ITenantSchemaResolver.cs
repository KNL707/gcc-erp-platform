namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Resolves the SQL Server schema name for a given bounded context
/// within the current tenant's database.
///
/// Schema naming convention:
///   Silo model: each tenant DB has schemas named by context short name
///   e.g. "enterprise", "crm", "sales", "marketing", "ledger", "security"
///
/// This resolver is used by every DbContext in OnModelCreating:
///   modelBuilder.HasDefaultSchema(_schemaResolver.Resolve("crm"));
///
/// Context short name registry (see ContextRegistry):
///   EnterpriseStructure  → "enterprise"
///   SecurityAndAccess    → "security"
///   FinancialLedger      → "ledger"
///   CustomerRelationship → "crm"
///   SalesManagement      → "sales"
///   CampaignManagement   → "marketing"
///   AccountsReceivable   → "ar"
///   AccountsPayable      → "ap"
///   TaxCompliance        → "tax"
///   Inventory            → "inventory"
///   Procurement          → "procurement"
///   HumanCapitalManagement → "hcm"
/// </summary>
public interface ITenantSchemaResolver
{
    /// <summary>
    /// Returns the SQL Server schema name for the specified context short name.
    /// </summary>
    /// <param name="contextShortName">
    /// The short name of the bounded context (e.g. "crm", "sales").
    /// Must be a registered value in ContextRegistry.All.
    /// </param>
    /// <returns>The schema name to use in HasDefaultSchema().</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when the contextShortName is not registered.
    /// </exception>
    string Resolve(string contextShortName);
}
