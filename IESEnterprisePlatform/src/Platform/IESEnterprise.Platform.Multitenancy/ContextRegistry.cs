namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Canonical registry of all bounded context short names and their
/// corresponding SQL Server schema names.
///
/// Used by:
/// - ITenantSchemaResolver to validate and resolve schema names
/// - TenantMigrationOrchestrator to enumerate contexts during migration
/// - Provisioning to create schemas during tenant setup
///
/// When adding a new bounded context:
/// 1. Add an entry to the Schemas dictionary
/// 2. Add the short name to the Phase-appropriate list
/// 3. Update CONTEXT_MAP.md
/// </summary>
public static class ContextRegistry
{
    /// <summary>
    /// Maps each bounded context short name to its SQL Server schema name.
    /// Schema names are lowercase, single-word identifiers.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Schemas =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Phase 1 — Active
            ["enterprise"] = "enterprise",   // EnterpriseStructure
            ["security"] = "security",     // SecurityAndAccess
            ["ledger"] = "ledger",       // FinancialLedger
            ["crm"] = "crm",          // CustomerRelationship
            ["sales"] = "sales",        // SalesManagement
            ["marketing"] = "marketing",    // CampaignManagement
            ["audit"] = "audit",        // AuditLog
            ["aiorch"] = "aiorch",      // AiOrchestration — AI Platform Upgrade, Track AG
            ["activitylog"] = "activitylog", // ActivityLog — Productivity Gap Closure Plan, Track 1

            // Phase 2 — Stubs exist, schemas created at provisioning
            ["ar"] = "ar",          // AccountsReceivable
            ["ap"] = "ap",          // AccountsPayable
            ["tax"] = "tax",         // TaxCompliance
            ["inventory"] = "inventory",   // Inventory
            ["procurement"] = "procurement", // Procurement
            ["hcm"] = "hcm",         // HumanCapitalManagement

            // Phase 3
            ["orders"] = "orders",         // OrderManagement
            ["service"] = "service",        // ServiceManagement
            ["projects"] = "projects",       // ProjectManagement
        };

    /// <summary>All registered context short names.</summary>
    public static IReadOnlyCollection<string> All =>
        Schemas.Keys.ToList().AsReadOnly();

    /// <summary>Context short names active in Phase 1.</summary>
    public static IReadOnlyCollection<string> Phase1 =>
        ["enterprise", "security", "ledger", "crm", "sales", "marketing", "audit", "aiorch", "activitylog"];

    /// <summary>Context short names introduced in Phase 2.</summary>
    public static IReadOnlyCollection<string> Phase2 =>
        ["ar", "ap", "tax", "inventory", "procurement", "hcm"];

    /// <summary>
    /// Returns the SQL Server schema name for the given context short name.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown for unknown context names.</exception>
    public static string GetSchema(string contextShortName)
    {
        if (Schemas.TryGetValue(contextShortName, out var schema))
            return schema;

        throw new ArgumentException(
            $"Context short name '{contextShortName}' is not registered in ContextRegistry. " +
            $"Registered names: {string.Join(", ", Schemas.Keys)}",
            nameof(contextShortName));
    }

    /// <summary>Returns true when the context short name is registered.</summary>
    public static bool IsRegistered(string contextShortName) =>
        Schemas.ContainsKey(contextShortName);
}