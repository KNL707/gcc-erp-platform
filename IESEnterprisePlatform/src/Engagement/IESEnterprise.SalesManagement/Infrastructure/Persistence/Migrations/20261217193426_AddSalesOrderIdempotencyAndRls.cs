using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesOrderIdempotencyAndRls : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_SalesOrders_TenantId_SourceQuoteId",
                schema: "sales",
                table: "SalesOrders",
                columns: new[] { "TenantId", "SourceQuoteId" },
                unique: true,
                filter: "[SourceQuoteId] IS NOT NULL");
            migrationBuilder.Sql(@"
                    CREATE FUNCTION sales.fn_TenantAccessPredicate_BySalesOrder(@SalesOrderId uniqueidentifier)
                    RETURNS TABLE WITH SCHEMABINDING
                    AS RETURN SELECT 1 AS fn_result
                       WHERE IS_MEMBER('db_owner') = 1
                          OR EXISTS (SELECT 1 FROM sales.SalesOrders o
                                     WHERE o.Id = @SalesOrderId
                                       AND o.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier));");
            migrationBuilder.Sql(@"
                    CREATE FUNCTION sales.fn_TenantAccessPredicate_ByCommissionPlan(@CommissionPlanId uniqueidentifier)
                    RETURNS TABLE WITH SCHEMABINDING
                    AS RETURN SELECT 1 AS fn_result
                       WHERE IS_MEMBER('db_owner') = 1
                          OR EXISTS (SELECT 1 FROM sales.CommissionPlans p
                                     WHERE p.Id = @CommissionPlanId
                                       AND p.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier));");
            migrationBuilder.Sql(@"
                    CREATE FUNCTION sales.fn_TenantAccessPredicate_ByCommissionRecord(@CommissionRecordId uniqueidentifier)
                    RETURNS TABLE WITH SCHEMABINDING
                    AS RETURN SELECT 1 AS fn_result
                       WHERE IS_MEMBER('db_owner') = 1
                          OR EXISTS (SELECT 1 FROM sales.CommissionRecords r
                                     WHERE r.Id = @CommissionRecordId
                                       AND r.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier));");

            // Extend the EXISTING policy (created in AddTenantRlsPolicySales) - do not create a second one.
            migrationBuilder.Sql(@"
                    ALTER SECURITY POLICY sales.TenantAccessPolicy
                    ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesOrders,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesOrders AFTER INSERT,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesOrders AFTER UPDATE,
                    ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.CommissionPlans,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.CommissionPlans AFTER INSERT,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.CommissionPlans AFTER UPDATE,
                    ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.CommissionRecords,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.CommissionRecords AFTER INSERT,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.CommissionRecords AFTER UPDATE,
                    ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_BySalesOrder(SalesOrderId) ON sales.SalesOrderLines,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate_BySalesOrder(SalesOrderId) ON sales.SalesOrderLines AFTER INSERT,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate_BySalesOrder(SalesOrderId) ON sales.SalesOrderLines AFTER UPDATE,
                    ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_ByCommissionPlan(CommissionPlanId) ON sales.CommissionPlanTiers,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate_ByCommissionPlan(CommissionPlanId) ON sales.CommissionPlanTiers AFTER INSERT,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate_ByCommissionPlan(CommissionPlanId) ON sales.CommissionPlanTiers AFTER UPDATE,
                    ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_ByCommissionRecord(CommissionRecordId) ON sales.CommissionLines,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate_ByCommissionRecord(CommissionRecordId) ON sales.CommissionLines AFTER INSERT,
                    ADD BLOCK  PREDICATE sales.fn_TenantAccessPredicate_ByCommissionRecord(CommissionRecordId) ON sales.CommissionLines AFTER UPDATE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                ALTER SECURITY POLICY sales.TenantAccessPolicy
                DROP FILTER PREDICATE ON sales.SalesOrders, DROP BLOCK PREDICATE ON sales.SalesOrders AFTER INSERT, DROP BLOCK PREDICATE ON sales.SalesOrders AFTER UPDATE,
                DROP FILTER PREDICATE ON sales.CommissionPlans, DROP BLOCK PREDICATE ON sales.CommissionPlans AFTER INSERT, DROP BLOCK PREDICATE ON sales.CommissionPlans AFTER UPDATE,
                DROP FILTER PREDICATE ON sales.CommissionRecords, DROP BLOCK PREDICATE ON sales.CommissionRecords AFTER INSERT, DROP BLOCK PREDICATE ON sales.CommissionRecords AFTER UPDATE,
                DROP FILTER PREDICATE ON sales.SalesOrderLines, DROP BLOCK PREDICATE ON sales.SalesOrderLines AFTER INSERT, DROP BLOCK PREDICATE ON sales.SalesOrderLines AFTER UPDATE,
                DROP FILTER PREDICATE ON sales.CommissionPlanTiers, DROP BLOCK PREDICATE ON sales.CommissionPlanTiers AFTER INSERT, DROP BLOCK PREDICATE ON sales.CommissionPlanTiers AFTER UPDATE,
                DROP FILTER PREDICATE ON sales.CommissionLines, DROP BLOCK PREDICATE ON sales.CommissionLines AFTER INSERT, DROP BLOCK PREDICATE ON sales.CommissionLines AFTER UPDATE;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate_BySalesOrder;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate_ByCommissionPlan;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate_ByCommissionRecord;");

            migrationBuilder.DropIndex(
                name: "UX_SalesOrders_TenantId_SourceQuoteId",
                schema: "sales",
                table: "SalesOrders");
        }
    }
}
