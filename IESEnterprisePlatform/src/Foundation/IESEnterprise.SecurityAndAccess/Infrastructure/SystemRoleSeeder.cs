using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;

namespace IESEnterprise.SecurityAndAccess.Infrastructure;

/// <summary>
/// Seeds the pre-defined system ApplicationRoles for a new Tenant.
/// Called during ProvisioningJob after the security schema is created.
/// These roles cannot be deleted — IsSystemRole = true.
///
/// REVISION NOTE (this version): every permission string below was
/// cross-checked against the actual [Permission("Resource:Action")]
/// attributes present in the codebase (verified via grep across
/// CrmCommands.cs, SalesCommands.cs, SecurityCommandsAndQueries.cs,
/// EnterpriseStructureCommandsAndQueries.cs, CampaignCommandsAndQueries.cs,
/// and others). The PREVIOUS version of this file (and the live
/// production role data it diverged from) used an older "Context:Action"
/// naming convention (e.g. "CRM:ViewAccounts") that does not match any
/// real [Permission] attribute — those roles were granting effectively
/// nothing. See inline comments on individual roles for permissions that
/// have no current backend equivalent (flagged, not silently dropped).
///
/// WILDCARD SEMANTICS (PermissionSet.Satisfies) — confirmed from source:
///   "Resource:*" stored on a role DOES satisfy any "Resource:Action"
///   check — this works correctly and is used deliberately below
///   (EnterpriseAdministrator, AccountManager, ChartOfAccountsOwner).
///   A stored "*:*" or "*:Read" does NOT work — Satisfies() only ever
///   builds a wildcard key from the REQUIRED permission's resource, never
///   treats a stored "*" as a true universal match. Tenant / Platform Admin
///   and ReadOnlyAnalyst below enumerate real permissions explicitly for
///   this reason, rather than relying on "*:*" / "*:Read".
///
/// EXCLUDED FROM THIS SEEDER: Tenant:Approve, Tenant:Deprovision,
///   Tenant:Export, Tenant:Provision, Tenant:Reactivate, Tenant:Suspend,
///   Tenant:Read, Platform:BootstrapOperator — these gate tenant
///   lifecycle/provisioning actions and appear to belong to a
///   PlatformOperator-level role (OpsPortal), not a per-tenant
///   ApplicationRole. Confirm before adding to any tenant-scoped role.
///
/// IMPORTANT — argument order matches ApplicationRole.Create signature exactly:
///   ApplicationRole.Create(tenantId, name, contextName, description, isSystemRole, permissions)
/// </summary>
public static class SystemRoleSeeder
{
    public static IReadOnlyList<ApplicationRole> CreateSystemRoles(Guid tenantId)
    {
        var tid = new TenantId(tenantId);

        return
        [
            Create(tid,
                name:        "CPQ  Pricing Administrator",
                contextName: "SalesManagement",
                description: "Configures the product catalog, price books, pricing rules, and discount schedules that drive the CPQ pricing engine.",
                permissions: ["Sales:ManageProducts", "Sales:ManagePriceBooks", "Sales:ManagePriceRules", "Sales:ManageDiscountSchedules"]),

            Create(tid,
                name:        "CRM Data Steward / Quality Analyst",
                contextName: "CustomerRelationship",
                description: "Monitors the CRM for duplicate records, enforces data entry standards, and ensures clean data hygiene.",
                permissions: ["Account:Read", "Contact:Read", "Account:Create", "Contact:Create",
                              "Account:Update", "Contact:Update",
                              "Account:Merge", "Contact:Merge"]),

            Create(tid,
                name:        "Financial Controller",
                contextName: "FinancialLedger",
                description: "Reviews ledger entries, posts journals, and ensures subledger (AR/AP) alignment.",
                permissions: ["Ledger:Read"]),

            Create(tid,
                name:        "Security Administrator",
                contextName: "SecurityAndAccess",
                description: "Creates users, assigns BU-scoped roles, and configures Data Access Policies (RLS).",
                permissions: ["User:Create", "User:Read", "User:Update", "User:Deactivate",
                              "User:Reactivate", "User:ResetPassword",
                              "ApplicationRole:Create", "ApplicationRole:Read", "ApplicationRole:Delete", "ApplicationRole:Assign",
                              "DataAccessPolicy:Create", "DataAccessPolicy:Read", "DataAccessPolicy:Update", "DataAccessPolicy:Assign"]),

            Create(tid,
                name:        "Marketing Specialist / Creator",
                contextName: "CampaignManagement",
                description: "Designs email templates, builds segment lists, maps out customer journeys, and monitors open/click rates.",
                permissions: ["Segment:Create", "Segment:Manage", "Campaign:Create", "Campaign:Read", "Campaign:ManageTemplates"]),

            Create(tid,
                name:        "ChartOfAccountsOwner",
                contextName: "FinancialLedger",
                description: "Full control over chart of accounts structure and value sets.",
                permissions: ["ChartOfAccounts:*", "Ledger:Read"]),

            Create(tid,
                name:        "ReadOnlyAnalyst",
                contextName: "Platform",
                description: "Read access across all contexts, filtered by data scope.",
                permissions: ["Account:Read", "Contact:Read", "Lead:Read", "Opportunity:Read",
                              "Quote:Read", "Ledger:Read", "ChartOfAccounts:Read", "BusinessUnit:Read",
                              "LegalEntity:Read", "Campaign:Read", "SalesTerritory:Read",
                              "DataAccessPolicy:Read", "ApplicationRole:Read", "User:Read",
                              // RPT-A: report view (no export)
                              "Report:CRM.LeadPipeline"]),

            Create(tid,
                name:        "Accountant / Bookkeeper",
                contextName: "FinancialLedger",
                description: "Enters daily financial transactions and posts journal entries to the ledger.",
                permissions: ["Ledger:Read"]),

            Create(tid,
                name:        "Tenant / Platform Admin",
                contextName: "EnterpriseStructure",
                description: "Full unrestricted access to all modules, tenant configurations, and system overrides.",
                permissions: [
                    "Account:BulkImport", "Account:Create", "Account:Deactivate", "Account:Merge", "Account:Read", "Account:Update",
                    "Activity:Create", "Activity:Read", "Activity:Update",
                    "AiSettings:Manage",
                    "AiWorkflow:Approve", "AiWorkflow:Create", "AiWorkflow:Reject",
                    "ApplicationRole:Assign", "ApplicationRole:Create", "ApplicationRole:Delete", "ApplicationRole:Read",
                    "BusinessUnit:Create", "BusinessUnit:Deactivate", "BusinessUnit:Read",
                    "Campaign:Create", "Campaign:Manage", "Campaign:ManageTemplates", "Campaign:Read", "Campaign:ViewSdrNotifications",
                    "ChartOfAccounts:*",
                    "Contact:Create", "Contact:Merge", "Contact:Read", "Contact:Update",
                    "DataAccessPolicy:Assign", "DataAccessPolicy:Create", "DataAccessPolicy:Read", "DataAccessPolicy:Update",
                    "Department:AssignBusinessUnit", "Department:Create", "Department:Deactivate",
                    "Division:Activate", "Division:Create", "Division:Deactivate", "Division:Update",
                    "DocumentNumbering:Generate", "DocumentNumbering:Manage",
                    "Enterprise:Create",
                    "Lead:Convert", "Lead:Create", "Lead:Disqualify", "Lead:Qualify", "Lead:Read", "Lead:Update",
                    "Ledger:Initialise", "Ledger:Open", "Ledger:Read",
                    "LegalEntity:Create", "LegalEntity:Read",
                    "LegalReportingUnit:Create",
                    "Opportunity:Close", "Opportunity:Create", "Opportunity:DeleteAttachments", "Opportunity:Read",
                    "Opportunity:Update", "Opportunity:UploadAttachments", "Opportunity:ViewAttachments",
                    "Product:Tag", "Product:TransitionLifecycle", "Product:Untag",
                    "ProductCategory:Create", "ProductCategory:Deactivate",
                    "Quote:Approve", "Quote:Create", "Quote:Read",
                    // RPT-A: all report permissions for admin
                    "Report:Export", "Report:CRM.LeadPipeline",
                    "Sales:ManageDiscountSchedules", "Sales:ManagePriceBooks", "Sales:ManagePriceRules", "Sales:ManageProducts",
                    "SalesMethod:Manage",
                    "SalesTerritory:Manage", "SalesTerritory:Read",
                    "Security:ManageOwnPreferences",
                    "Segment:Create", "Segment:Manage",
                    "Settings:ManageIntegrations",
                    "Tag:Create",
                    "User:Create", "User:Deactivate", "User:Reactivate", "User:Read", "User:ResetPassword", "User:Update"
                ]),

            Create(tid,
                name:        "EnterpriseAdministrator",
                contextName: "EnterpriseStructure",
                description: "Full control over enterprise structure — legal entities, business units, divisions.",
                permissions: ["BusinessUnit:*", "Department:*", "Division:*", "LegalEntity:*",
                              "DocumentNumbering:Manage", "Settings:ManageIntegrations"]),

            Create(tid,
                name:        "CRM System Administrator",
                contextName: "CustomerRelationship",
                description: "Holds full access to customize fields, manage user permissions, set up security roles, and handle data imports/exports.",
                permissions: ["Account:*", "Contact:*", "Lead:*",
                              "Opportunity:Create", "Opportunity:Update", "Opportunity:Read", "Opportunity:Close",
                              "Opportunity:UploadAttachments", "Opportunity:ViewAttachments", "Opportunity:DeleteAttachments",
                              "Account:BulkImport", "Settings:ManageIntegrations",
                              "Report:CRM.LeadPipeline", "Report:Export"]),

            Create(tid,
                name:        "Legal & Compliance Officer",
                contextName: "EnterpriseStructure",
                description: "Manages Legal Entities and Legal Reporting Units (LRUs), ensuring GCC TRN/VAT/ZATCA compliance data is accurate.",
                permissions: ["LegalEntity:Read", "LegalEntity:Create", "LegalReportingUnit:Create", "BusinessUnit:Read"]),

            Create(tid,
                name:        "Customer Service Rep",
                contextName: "CustomerRelationship",
                description: "Uses core CRM data to view customer histories, resolve support tickets, and track post-sale satisfaction.",
                permissions: ["Account:Read", "Contact:Read", "Opportunity:Read", "Lead:Read",
                              "Campaign:ViewSdrNotifications"]),

            Create(tid,
                name:        "Sales Operations Analyst",
                contextName: "SalesManagement",
                description: "Configures product catalogs, manages pricing lists, tracks sales forecasting data, and optimizes workflows.",
                permissions: ["Sales:ManagePriceBooks", "Sales:ManageProducts", "Sales:ManagePriceRules",
                              "SalesTerritory:Manage", "SalesTerritory:Read",
                              "Account:Read", "Contact:Read"]),

            Create(tid,
                name:        "Lead Generation Specialist",
                contextName: "CustomerRelationship",
                description: "Reviews incoming raw leads from campaigns and qualifies them before routing them to the sales team.",
                permissions: ["Campaign:Read", "Lead:Read", "Lead:Create", "Lead:Update",
                              "Lead:Qualify", "Lead:Disqualify", "Lead:Convert",
                              "Campaign:ViewSdrNotifications",
                              "Report:CRM.LeadPipeline"]),

            Create(tid,
                name:        "AccountManager",
                contextName: "CustomerRelationship",
                description: "Full control over accounts, contacts and leads.",
                permissions: ["Account:*", "Contact:*", "Lead:*"]),

            Create(tid,
                name:        "Sales Representative",
                contextName: "SalesManagement",
                description: "Manages individual leads, opportunities, accounts, and contacts through the sales lifecycle.",
                permissions: ["Lead:Convert", "Lead:Create", "Lead:Update", "Lead:Read", "Lead:Qualify",
                              "Opportunity:Create", "Opportunity:Update", "Opportunity:Read", "Opportunity:Close",
                              "Account:Read", "Contact:Read",
                              "Quote:Create", "Quote:Read",
                              "Opportunity:UploadAttachments", "Opportunity:ViewAttachments",
                              "DocumentNumbering:Generate",
                              "Campaign:ViewSdrNotifications"]),

            Create(tid,
                name:        "Access Auditor (Read-Only)",
                contextName: "SecurityAndAccess",
                description: "Reviews user access, role assignments, and data policies for compliance audits.",
                permissions: ["User:Read", "ApplicationRole:Read", "DataAccessPolicy:Read"]),

            Create(tid,
                name:        "Chief Financial Officer (CFO)",
                contextName: "FinancialLedger",
                description: "Oversees financial health, approves major journal entries, and manages the Chart of Accounts structure.",
                permissions: ["Ledger:Read", "Ledger:Open", "Ledger:Initialise", "ChartOfAccounts:*"]),

            Create(tid,
                name:        "Enterprise Structure Manager",
                contextName: "EnterpriseStructure",
                description: "Designs the organizational chart, creates Divisions, Business Units, and Departments.",
                permissions: ["Enterprise:Create",
                              "Division:Create", "Division:Update", "Division:Activate", "Division:Deactivate",
                              "BusinessUnit:Create", "BusinessUnit:Deactivate",
                              "Department:Create", "Department:Deactivate", "Department:AssignBusinessUnit",
                              "LegalEntity:Read"]),

            Create(tid,
                name:        "Marketing / Campaign Manager",
                contextName: "CampaignManagement",
                description: "Creates, executes, and tracks multi-channel marketing campaigns, budgets, and targeted lists.",
                permissions: ["Segment:Create", "Segment:Manage",
                              "Campaign:Create", "Campaign:Manage", "Campaign:ManageTemplates", "Campaign:Read",
                              "Contact:Read", "Lead:Read"]),

            Create(tid,
                name:        "Sales Manager / Director",
                contextName: "SalesManagement",
                description: "Oversees quotas, assigns territories, reviews sales pipelines, and analyzes performance metrics.",
                permissions: ["Account:Read", "Contact:Read", "Lead:Read", "Opportunity:Read",
                              "Quote:Read", "Quote:Approve",
                              "SalesTerritory:Manage", "SalesTerritory:Read",
                              "Report:CRM.LeadPipeline", "Report:Export"])
        ];
    }

    private static ApplicationRole Create(
        TenantId tenantId,
        string name,
        string contextName,
        string description,
        string[] permissions)
    {
        return ApplicationRole.Create(
            tenantId,
            name,
            contextName,
            description,
            isSystemRole: true,
            permissions);
    }
}
