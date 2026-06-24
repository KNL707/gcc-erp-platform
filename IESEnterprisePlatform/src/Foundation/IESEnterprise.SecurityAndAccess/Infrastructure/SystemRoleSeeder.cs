using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;

namespace IESEnterprise.SecurityAndAccess.Infrastructure;

/// <summary>
/// Seeds the pre-defined system ApplicationRoles for a new Tenant.
/// Called during ProvisioningJob after the security schema is created.
/// These roles cannot be deleted — IsSystemRole = true.
///
/// IMPORTANT — argument order matches ApplicationRole.Create signature exactly:
///   ApplicationRole.Create(tenantId, name, contextName, description, isSystemRole, permissions)
/// The previous version had description and contextName swapped, which caused
/// roles to be stored with wrong ContextName values in the database.
/// </summary>
public static class SystemRoleSeeder
{
    public static IReadOnlyList<ApplicationRole> CreateSystemRoles(Guid tenantId)
    {
        var tid = new TenantId(tenantId);

        return
        [
            Create(tid,
                name:        "EnterpriseAdministrator",
                contextName: "EnterpriseStructure",
                description: "Full control over enterprise structure — legal entities, business units, divisions.",
                permissions: ["LegalEntity:*", "BusinessUnit:*", "Division:*", "Department:*"]),

            Create(tid,
                name:        "Security Administrator",
                contextName: "SecurityAndAccess",
                description: "Manages users, role assignments and data access policies.",
                permissions: ["User:*", "ApplicationRole:Assign", "DataAccessPolicy:*"]),

            Create(tid,
                name:        "Financial Controller",
                contextName: "FinancialLedger",
                description: "Read access to ledgers and chart of accounts. Can post journal entries.",
                permissions: ["Ledger:Read", "ChartOfAccounts:Read", "JournalEntry:Post"]),

            Create(tid,
                name:        "ChartOfAccountsOwner",
                contextName: "FinancialLedger",
                description: "Full control over chart of accounts structure and value sets.",
                permissions: ["ChartOfAccounts:*", "AccountSegment:*", "ValueSet:*"]),

            Create(tid,
                name:        "Sales Manager / Director",
                contextName: "SalesManagement",
                description: "Full control over opportunities, quotes and sales territories.",
                permissions: ["Opportunity:*", "Quote:*", "PriceList:Read", "SalesTerritory:Manage"]),

            Create(tid,
                name:        "Sales Representative",
                contextName: "SalesManagement",
                description: "Can view own opportunities and create quotes.",
                permissions: ["Opportunity:ReadOwned", "Opportunity:Update", "Quote:Create"]),

            Create(tid,
                name:        "AccountManager",
                contextName: "CustomerRelationship",
                description: "Full control over accounts, contacts and leads.",
                permissions: ["Account:*", "Contact:*", "Lead:*"]),

            Create(tid,
                name:        "Marketing / Campaign Manager",
                contextName: "CampaignManagement",
                description: "Full control over campaigns and campaign budgets.",
                permissions: ["Campaign:*", "CampaignBudget:Approve", "CampaignSegment:*"]),

            Create(tid,
                name:        "Marketing Specialist / Creator",
                contextName: "CampaignManagement",
                description: "Can execute campaigns and record responses.",
                permissions: ["Campaign:Execute", "CampaignResponse:Record"]),

            Create(tid,
                name:        "ReadOnlyAnalyst",
                contextName: "Platform",
                description: "Read access across all contexts, filtered by data scope.",
                permissions: ["*:Read"]),
        ];
    }

    // Private helper — named arguments used deliberately to make order explicit
    // and prevent future argument-order regressions.
    private static ApplicationRole Create(
        TenantId tenantId,
        string name,
        string contextName,
        string description,
        IEnumerable<string> permissions)
        => ApplicationRole.Create(
            tenantId: tenantId,
            name: name,
            contextName: contextName,
            description: description,
            isSystemRole: true,
            permissions: permissions);
}