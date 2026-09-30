using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Security;

public sealed class SecurityRolePermissionsDefinition : IReportDefinition
{
    public string Key => "security.role-permissions";
    public string Module => "Security";
    public string Title => "Role Permissions";
    public string RequiredPermission => "Report:Security.RolePermissions";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("RoleName", "Role", ReportColumnType.String),
        new("ContextName", "Context", ReportColumnType.String),
        new("IsSystemRole", "System", ReportColumnType.String),
        new("Permission", "Permission", ReportColumnType.String),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("RoleName", "Role name contains", ReportFilterType.Text),
        new("Permission", "Permission contains", ReportFilterType.Text),
        new("SystemOnly", "System roles only", ReportFilterType.Select, ["Yes"]),
    ];
}
