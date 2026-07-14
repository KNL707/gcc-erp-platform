using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantRlsPolicySales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Session 4 (RLS_Standard_Pool_Plan_Tenancy_v2.md) — sales is the first
            // schema in this rollout where not every table carries its own TenantId.
            // Confirmed via sys.columns query: PriceLists, Quotes, SalesMethods,
            // SalesPipelineEntries, SalesTerritories have it directly. PriceListItems,
            // QuoteLines, QuoteApprovals, SalesRepresentatives, SalesStages do NOT —
            // they're child entities scoped only through a parent FK. A direct-equality
            // predicate cannot apply to them (no column to compare); instead each gets
            // a join-based predicate that looks up TenantId via its parent table.

            // ── Standard predicate — direct TenantId tables ──────────────────────
            migrationBuilder.Sql(@"
                CREATE FUNCTION sales.fn_TenantAccessPredicate(@TenantId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier)
                      OR IS_MEMBER('db_owner') = 1;");

            // ── Join-based predicates — child tables with no direct TenantId ─────
            migrationBuilder.Sql(@"
                CREATE FUNCTION sales.fn_TenantAccessPredicate_ByPriceList(@PriceListId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE IS_MEMBER('db_owner') = 1
                      OR EXISTS (
                          SELECT 1 FROM sales.PriceLists pl
                          WHERE pl.Id = @PriceListId
                            AND pl.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier));");

            migrationBuilder.Sql(@"
                CREATE FUNCTION sales.fn_TenantAccessPredicate_ByQuote(@QuoteId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE IS_MEMBER('db_owner') = 1
                      OR EXISTS (
                          SELECT 1 FROM sales.Quotes q
                          WHERE q.Id = @QuoteId
                            AND q.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier));");

            migrationBuilder.Sql(@"
                CREATE FUNCTION sales.fn_TenantAccessPredicate_BySalesTerritory(@SalesTerritoryId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE IS_MEMBER('db_owner') = 1
                      OR EXISTS (
                          SELECT 1 FROM sales.SalesTerritories st
                          WHERE st.Id = @SalesTerritoryId
                            AND st.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier));");

            migrationBuilder.Sql(@"
                CREATE FUNCTION sales.fn_TenantAccessPredicate_BySalesMethod(@SalesMethodId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE IS_MEMBER('db_owner') = 1
                      OR EXISTS (
                          SELECT 1 FROM sales.SalesMethods sm
                          WHERE sm.Id = @SalesMethodId
                            AND sm.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier));");

            // ── Security policy — all 10 tables ──────────────────────────────────
            migrationBuilder.Sql(@"
                CREATE SECURITY POLICY sales.TenantAccessPolicy
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.PriceLists,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.PriceLists AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.PriceLists AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.Quotes,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.Quotes AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.Quotes AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesMethods,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesMethods AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesMethods AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesPipelineEntries,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesPipelineEntries AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesPipelineEntries AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesTerritories,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesTerritories AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesTerritories AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_ByPriceList(PriceListId) ON sales.PriceListItems,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByPriceList(PriceListId) ON sales.PriceListItems AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByPriceList(PriceListId) ON sales.PriceListItems AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_ByQuote(QuoteId) ON sales.QuoteLines,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByQuote(QuoteId) ON sales.QuoteLines AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByQuote(QuoteId) ON sales.QuoteLines AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_ByQuote(QuoteId) ON sales.QuoteApprovals,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByQuote(QuoteId) ON sales.QuoteApprovals AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByQuote(QuoteId) ON sales.QuoteApprovals AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_BySalesTerritory(SalesTerritoryId) ON sales.SalesRepresentatives,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_BySalesTerritory(SalesTerritoryId) ON sales.SalesRepresentatives AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_BySalesTerritory(SalesTerritoryId) ON sales.SalesRepresentatives AFTER UPDATE,
                ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_BySalesMethod(SalesMethodId) ON sales.SalesStages,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_BySalesMethod(SalesMethodId) ON sales.SalesStages AFTER INSERT,
                ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_BySalesMethod(SalesMethodId) ON sales.SalesStages AFTER UPDATE
                WITH (STATE = ON);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS sales.TenantAccessPolicy;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate_ByPriceList;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate_ByQuote;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate_BySalesTerritory;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate_BySalesMethod;");
        }
    }
}