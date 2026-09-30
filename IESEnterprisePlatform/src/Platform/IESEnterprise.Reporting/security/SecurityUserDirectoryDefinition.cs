using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Security;

public sealed class SecurityUserDirectoryDefinition : IReportDefinition
{
    public string Key => "security.user-directory";
    public string Module => "Security";
    public string Title => "User Directory";
    public string RequiredPermission => "Report:Security.UserDirectory";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Email", "Email", ReportColumnType.String),
        new("FullName", "Full Name", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("ActiveRoles", "Active Roles", ReportColumnType.Integer),
        new("DapCount", "DAP Policies", ReportColumnType.Integer),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd"),
        new("LastLoginAt", "Last Login", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Status", "Status", ReportFilterType.Select, ["Active", "Inactive"]),
        new("MissingDap", "DAP coverage", ReportFilterType.Select,
        [
            "Has DAP", "Missing DAP"
        ]),
    ];
}
