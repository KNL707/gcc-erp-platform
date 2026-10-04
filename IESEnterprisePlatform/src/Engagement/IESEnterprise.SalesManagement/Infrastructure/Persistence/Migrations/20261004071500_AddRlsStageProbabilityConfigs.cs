using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// FC-3 — add StageProbabilityConfigs to the existing sales.TenantAccessPolicy
    /// (same direct TenantId predicate as SalesPipelineEntries / Quotes).
    /// </summary>
    public partial class AddRlsStageProbabilityConfigs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantAccessPolicy' AND SCHEMA_NAME(schema_id) = N'sales')
AND EXISTS (SELECT 1 FROM sys.tables t INNER JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE t.name = N'StageProbabilityConfigs' AND s.name = N'sales')
BEGIN
    ALTER SECURITY POLICY sales.TenantAccessPolicy
    ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.StageProbabilityConfigs,
    ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.StageProbabilityConfigs AFTER INSERT,
    ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.StageProbabilityConfigs AFTER UPDATE;
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantAccessPolicy' AND SCHEMA_NAME(schema_id) = N'sales')
BEGIN
    ALTER SECURITY POLICY sales.TenantAccessPolicy
    DROP FILTER PREDICATE ON sales.StageProbabilityConfigs,
    DROP BLOCK PREDICATE ON sales.StageProbabilityConfigs AFTER INSERT,
    DROP BLOCK PREDICATE ON sales.StageProbabilityConfigs AFTER UPDATE;
END
");
        }
    }
}
