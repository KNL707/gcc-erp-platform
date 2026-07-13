using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantRlsPolicyEnterprise : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
            CREATE FUNCTION enterprise.fn_TenantAccessPredicate(@TenantId uniqueidentifier)
            RETURNS TABLE
            WITH SCHEMABINDING
            AS RETURN SELECT 1 AS fn_result
               WHERE @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier)
                  OR IS_MEMBER('db_owner') = 1;");

            migrationBuilder.Sql(@"
            CREATE SECURITY POLICY enterprise.TenantAccessPolicy
            ADD FILTER PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.BusinessUnits,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.BusinessUnits AFTER INSERT,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.BusinessUnits AFTER UPDATE,
            ADD FILTER PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.DepartmentAssignments,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.DepartmentAssignments AFTER INSERT,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.DepartmentAssignments AFTER UPDATE,
            ADD FILTER PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Departments,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Departments AFTER INSERT,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Departments AFTER UPDATE,
            ADD FILTER PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Divisions,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Divisions AFTER INSERT,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Divisions AFTER UPDATE,
            ADD FILTER PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Enterprises,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Enterprises AFTER INSERT,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.Enterprises AFTER UPDATE,
            ADD FILTER PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.LegalEntities,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.LegalEntities AFTER INSERT,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.LegalEntities AFTER UPDATE,
            ADD FILTER PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.LegalReportingUnits,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.LegalReportingUnits AFTER INSERT,
            ADD BLOCK PREDICATE enterprise.fn_TenantAccessPredicate(TenantId) ON enterprise.LegalReportingUnits AFTER UPDATE
            WITH (STATE = ON);");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS enterprise.TenantAccessPolicy;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS enterprise.fn_TenantAccessPredicate;");
        }
    }
}
