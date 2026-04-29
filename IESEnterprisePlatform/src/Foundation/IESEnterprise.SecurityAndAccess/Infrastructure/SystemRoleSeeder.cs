using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Infrastructure;

/// <summary>
/// Seeds the pre-defined system ApplicationRoles for a new Tenant.
/// Called during ProvisioningJob after the security schema is created.
///
/// System roles match the pre-defined ApplicationRoles defined in ARCHITECTURE.md.
/// These roles cannot be deleted — IsSystemRole = true.
/// </summary>
public static class SystemRoleSeeder
{
    public static IReadOnlyList<ApplicationRole> CreateSystemRoles(Guid tenantId) =>
    [
        CreateRole("EnterpriseAdministrator",
            "Full control over enterprise structure — legal entities, business units, divisions.",
            "EnterpriseStructure", tenantId,
            ["LegalEntity:*", "BusinessUnit:*", "Division:*"]),

        CreateRole("SecurityAdministrator",
            "Manages users, role assignments and data access policies.",
            "SecurityAndAccess", tenantId,
            ["User:*", "ApplicationRole:Assign", "DataAccessPolicy:*"]),

        CreateRole("FinancialController",
            "Read access to ledgers and chart of accounts. Can post journal entries.",
            "FinancialLedger", tenantId,
            ["Ledger:Read", "ChartOfAccounts:Read", "JournalEntry:Post"]),

        CreateRole("ChartOfAccountsOwner",
            "Full control over chart of accounts structure and value sets.",
            "FinancialLedger", tenantId,
            ["ChartOfAccounts:*", "AccountSegment:*", "ValueSet:*"]),

        CreateRole("SalesManager",
            "Full control over opportunities, quotes and sales territories.",
            "SalesManagement", tenantId,
            ["Opportunity:*", "Quote:*", "PriceList:Read", "SalesTerritory:Manage"]),

        CreateRole("SalesRepresentative",
            "Can view own opportunities and create quotes.",
            "SalesManagement", tenantId,
            ["Opportunity:ReadOwned", "Opportunity:Update", "Quote:Create"]),

        CreateRole("AccountManager",
            "Full control over accounts, contacts and leads.",
            "CustomerRelationship", tenantId,
            ["Account:*", "Contact:*", "Lead:*"]),

        CreateRole("CampaignManager",
            "Full control over campaigns and campaign budgets.",
            "CampaignManagement", tenantId,
            ["Campaign:*", "CampaignBudget:Approve", "CampaignSegment:*"]),

        CreateRole("CampaignExecutor",
            "Can execute campaigns and record responses.",
            "CampaignManagement", tenantId,
            ["Campaign:Execute", "CampaignResponse:Record"]),

        CreateRole("ReadOnlyAnalyst",
            "Read access across all contexts, filtered by data scope.",
            "Platform", tenantId,
            ["*:Read"]),
    ];

    private static ApplicationRole CreateRole(
        string name,
        string description,
        string contextName,
        Guid tenantId,
        IEnumerable<string> permissionStrings)
    {
        var permissions = permissionStrings
            .Select(Permission.Parse)
            .ToList();

        return ApplicationRole.Create(
            name, description, contextName,
            permissions, tenantId, isSystemRole: true);
    }
}
