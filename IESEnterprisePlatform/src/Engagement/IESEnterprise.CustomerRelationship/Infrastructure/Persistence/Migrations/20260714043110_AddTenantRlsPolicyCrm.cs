using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantRlsPolicyCrm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                CREATE FUNCTION crm.fn_TenantAccessPredicate(@TenantId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier)
                      OR IS_MEMBER('db_owner') = 1;");

            migrationBuilder.Sql(@"
                CREATE SECURITY POLICY crm.TenantAccessPolicy
                ADD FILTER PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Accounts,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Accounts AFTER INSERT,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Accounts AFTER UPDATE,
                ADD FILTER PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Contacts,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Contacts AFTER INSERT,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Contacts AFTER UPDATE,
                ADD FILTER PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Leads,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Leads AFTER INSERT,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Leads AFTER UPDATE,
                ADD FILTER PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Opportunities,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Opportunities AFTER INSERT,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.Opportunities AFTER UPDATE,
                ADD FILTER PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.OpportunityStageAttachments,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.OpportunityStageAttachments AFTER INSERT,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.OpportunityStageAttachments AFTER UPDATE,
                ADD FILTER PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.OpportunityStageHistories,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.OpportunityStageHistories AFTER INSERT,
                ADD BLOCK PREDICATE crm.fn_TenantAccessPredicate(TenantId) ON crm.OpportunityStageHistories AFTER UPDATE
                WITH (STATE = ON);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS crm.TenantAccessPolicy;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS crm.fn_TenantAccessPredicate;");
        }
    }
}