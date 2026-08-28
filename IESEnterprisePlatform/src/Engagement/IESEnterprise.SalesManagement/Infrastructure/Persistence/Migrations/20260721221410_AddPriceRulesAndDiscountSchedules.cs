using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPriceRulesAndDiscountSchedules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ── FIX (this session) ───────────────────────────────────────────
            // Original Up() dropped PriceListItems/PriceLists directly, which
            // fails with "Cannot DROP TABLE ... because it is being referenced
            // by object 'TenantAccessPolicy'" — AddTenantRlsPolicySales (applied
            // 2026-07-14, one week before this migration) bound BOTH tables into
            // sales.TenantAccessPolicy, a SINGLE policy object covering all 10
            // sales tables. There is no way to detach just these two tables from
            // it, so the policy must be dropped in full, the schema restructure
            // applied, then the policy recreated for the 8 surviving tables.
            //
            // This means all 10 sales tables briefly lose RLS protection for the
            // duration of this migration. Acceptable for provisioning-time
            // migration against a fresh/mid-migration tenant database with no
            // live traffic — if this migration is ever re-run against a database
            // with active sessions, that window is worth being aware of.
            //
            // fn_TenantAccessPredicate_ByPriceList becomes orphaned once
            // PriceListItems is dropped (nothing left to reference it) and is
            // dropped here too. The other four predicate functions
            // (fn_TenantAccessPredicate, _ByQuote, _BySalesTerritory,
            // _BySalesMethod) are untouched and reused as-is when the policy
            // is recreated below.
            //
            // NOTE: the 6 new tables this migration creates (PriceBooks,
            // PriceBookEntries, PriceRules, DiscountSchedules,
            // DiscountScheduleTiers, PriceRuleConditions) are NOT added to RLS
            // protection here — that's a separate, still-open piece of work
            // (see R-1-style gap flagged in the Isolated-Tier Provisioning plan,
            // P8 writeup). Do not assume these tables are tenant-isolated on
            // Standard/Pool tier until that's addressed explicitly.
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS sales.TenantAccessPolicy;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sales.fn_TenantAccessPredicate_ByPriceList;");

            migrationBuilder.DropTable(
                name: "PriceListItems",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "PriceLists",
                schema: "sales");

            migrationBuilder.AddColumn<string>(
                name: "AppliedPricingMethod",
                schema: "sales",
                table: "QuoteLines",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PriceBookEntryId",
                schema: "sales",
                table: "QuoteLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProductId",
                schema: "sales",
                table: "QuoteLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DiscountSchedules",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EffectiveTo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountSchedules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PriceBooks",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceBooks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PriceRules",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    DiscountPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiscountScheduleTiers",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MinQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    MaxQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    DiscountPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    DiscountScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountScheduleTiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountScheduleTiers_DiscountSchedules_DiscountScheduleId",
                        column: x => x.DiscountScheduleId,
                        principalSchema: "sales",
                        principalTable: "DiscountSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PriceBookEntries",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    PriceBookId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceBookEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceBookEntries_PriceBooks_PriceBookId",
                        column: x => x.PriceBookId,
                        principalSchema: "sales",
                        principalTable: "PriceBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PriceRuleConditions",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Operator = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PriceRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceRuleConditions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceRuleConditions_PriceRules_PriceRuleId",
                        column: x => x.PriceRuleId,
                        principalSchema: "sales",
                        principalTable: "PriceRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountSchedules_TenantId",
                schema: "sales",
                table: "DiscountSchedules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountSchedules_TenantId_BusinessUnitId_IsActive",
                schema: "sales",
                table: "DiscountSchedules",
                columns: new[] { "TenantId", "BusinessUnitId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountScheduleTiers_DiscountScheduleId",
                schema: "sales",
                table: "DiscountScheduleTiers",
                column: "DiscountScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceBookEntries_PriceBookId",
                schema: "sales",
                table: "PriceBookEntries",
                column: "PriceBookId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceBookEntries_ProductId",
                schema: "sales",
                table: "PriceBookEntries",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceBooks_TenantId",
                schema: "sales",
                table: "PriceBooks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceBooks_TenantId_BusinessUnitId_IsActive",
                schema: "sales",
                table: "PriceBooks",
                columns: new[] { "TenantId", "BusinessUnitId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceRuleConditions_PriceRuleId",
                schema: "sales",
                table: "PriceRuleConditions",
                column: "PriceRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceRules_TenantId",
                schema: "sales",
                table: "PriceRules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceRules_TenantId_BusinessUnitId_IsActive",
                schema: "sales",
                table: "PriceRules",
                columns: new[] { "TenantId", "BusinessUnitId", "IsActive" });

            // ── FIX (this session, continued) ────────────────────────────────
            // Recreate sales.TenantAccessPolicy for the 8 surviving tables.
            // Identical predicates to AddTenantRlsPolicySales's original policy,
            // minus PriceLists/PriceListItems (dropped above) and the now-
            // orphaned fn_TenantAccessPredicate_ByPriceList function.
            migrationBuilder.Sql(@"
                CREATE SECURITY POLICY sales.TenantAccessPolicy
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
            // ── FIX (this session) ───────────────────────────────────────────
            // Mirror of the Up() fix: drop the 8-table policy before recreating
            // PriceLists/PriceListItems below, then restore the ORIGINAL
            // 10-table policy (with fn_TenantAccessPredicate_ByPriceList
            // recreated) so a full rollback returns the schema to exactly the
            // state AddTenantRlsPolicySales originally left it in.
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS sales.TenantAccessPolicy;");

            migrationBuilder.DropTable(
                name: "DiscountScheduleTiers",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "PriceBookEntries",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "PriceRuleConditions",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "DiscountSchedules",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "PriceBooks",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "PriceRules",
                schema: "sales");

            migrationBuilder.DropColumn(
                name: "AppliedPricingMethod",
                schema: "sales",
                table: "QuoteLines");

            migrationBuilder.DropColumn(
                name: "PriceBookEntryId",
                schema: "sales",
                table: "QuoteLines");

            migrationBuilder.DropColumn(
                name: "ProductId",
                schema: "sales",
                table: "QuoteLines");

            migrationBuilder.CreateTable(
                name: "PriceLists",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceLists", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PriceListItems",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PriceListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceListItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceListItems_PriceLists_PriceListId",
                        column: x => x.PriceListId,
                        principalSchema: "sales",
                        principalTable: "PriceLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PriceListItems_PriceListId",
                schema: "sales",
                table: "PriceListItems",
                column: "PriceListId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceLists_TenantId",
                schema: "sales",
                table: "PriceLists",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceLists_TenantId_BusinessUnitId_IsActive",
                schema: "sales",
                table: "PriceLists",
                columns: new[] { "TenantId", "BusinessUnitId", "IsActive" });

            // ── FIX (this session, continued) ────────────────────────────────
            // Restore fn_TenantAccessPredicate_ByPriceList (dropped in Up())
            // and recreate the ORIGINAL 10-table policy from
            // AddTenantRlsPolicySales, now that PriceLists/PriceListItems
            // exist again.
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
    }
}