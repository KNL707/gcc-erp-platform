using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;

namespace IESEnterprise.SecurityAndAccess.Infrastructure;

/// <summary>
/// Seeds the pre-defined system ApplicationRoles for a new Tenant.
/// Called during ProvisioningJob after the security schema is created.
/// These roles cannot be deleted — IsSystemRole = true.
/// </summary>
public static class SystemRoleSeeder
{
    public static IReadOnlyList<ApplicationRole> CreateSystemRoles(Guid tenantId)
    {
        var tid = new TenantId(tenantId);

        return
        [
            Create(tid, "EnterpriseAdministrator",
                "Full control over enterprise structure — legal entities, business units, divisions.",
                "EnterpriseStructure",
                ["LegalEntity:*", "BusinessUnit:*", "Division:*"]),

            Create(tid, "SecurityAdministrator",
                "Manages users, role assignments and data access policies.",
                "SecurityAndAccess",
                ["User:*", "ApplicationRole:Assign", "DataAccessPolicy:*"]),

            Create(tid, "FinancialController",
                "Read access to ledgers and chart of accounts. Can post journal entries.",
                "FinancialLedger",
                ["Ledger:Read", "ChartOfAccounts:Read", "JournalEntry:Post"]),

            Create(tid, "ChartOfAccountsOwner",
                "Full control over chart of accounts structure and value sets.",
                "FinancialLedger",
                ["ChartOfAccounts:*", "AccountSegment:*", "ValueSet:*"]),

            Create(tid, "SalesManager",
                "Full control over opportunities, quotes and sales territories.",
                "SalesManagement",
                ["Opportunity:*", "Quote:*", "PriceList:Read", "SalesTerritory:Manage"]),

            Create(tid, "SalesRepresentative",
                "Can view own opportunities and create quotes.",
                "SalesManagement",
                ["Opportunity:ReadOwned", "Opportunity:Update", "Quote:Create"]),

            Create(tid, "AccountManager",
                "Full control over accounts, contacts and leads.",
                "CustomerRelationship",
                ["Account:*", "Contact:*", "Lead:*"]),

            Create(tid, "CampaignManager",
                "Full control over campaigns and campaign budgets.",
                "CampaignManagement",
                ["Campaign:*", "CampaignBudget:Approve", "CampaignSegment:*"]),

            Create(tid, "CampaignExecutor",
                "Can execute campaigns and record responses.",
                "CampaignManagement",
                ["Campaign:Execute", "CampaignResponse:Record"]),

            Create(tid, "ReadOnlyAnalyst",
                "Read access across all contexts, filtered by data scope.",
                "Platform",
                ["*:Read"]),
        ];
    }

    private static ApplicationRole Create(
        TenantId tenantId,
        string name,
        string description,
        string contextName,
        IEnumerable<string> permissions)
        => ApplicationRole.Create(
            tenantId,
            name,
            description,
            contextName,
            isSystemRole: true,
            permissions);
}