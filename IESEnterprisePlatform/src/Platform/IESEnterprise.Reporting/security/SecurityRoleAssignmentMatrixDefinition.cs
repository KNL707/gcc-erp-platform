using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Security;

/// <summary>
/// User ↔ role assignment matrix including revoked assignments (closes access-review gap).
/// Tenant-scoped: roles are global within a tenant; BU access is via DAP (separate report).
/// </summary>
public sealed class SecurityRoleAssignmentMatrixDefinition : IReportDefinition
{
    public string Key => "security.role-assignment-matrix";
    public string Module => "Security";
    public string Title => "Role Assignment Matrix";
    public string RequiredPermission => "Report:Security.RoleAssignmentMatrix";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Email", "Email", ReportColumnType.String),
        new("FullName", "Full Name", ReportColumnType.String),
        new("UserActive", "User Active", ReportColumnType.String),
        new("RoleName", "Role", ReportColumnType.String),
        new("ContextName", "Context", ReportColumnType.String),
        new("IsSystemRole", "System Role", ReportColumnType.String),
        new("AssignmentStatus", "Assignment", ReportColumnType.String),
        new("AssignedAt", "Assigned", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("RevokedAt", "Revoked", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("AssignmentStatus", "Assignment", ReportFilterType.Select,
        [
            "Active", "Revoked"
        ]),
        new("UserActive", "User status", ReportFilterType.Select,
        [
            "Active", "Inactive"
        ]),
        new("RoleName", "Role name contains", ReportFilterType.Text),
    ];
}
