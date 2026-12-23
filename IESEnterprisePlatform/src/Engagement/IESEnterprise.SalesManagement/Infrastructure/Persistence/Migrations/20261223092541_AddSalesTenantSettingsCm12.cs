using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesTenantSettingsCm12 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SalesLookups_TenantId_Category",
                schema: "sales",
                table: "SalesLookups");

            migrationBuilder.RenameIndex(
                name: "IX_SalesLookups_TenantId_Category_Code",
                schema: "sales",
                table: "SalesLookups",
                newName: "UX_SalesLookups_Tenant_Category_Code");

            migrationBuilder.CreateTable(
                name: "SalesTenantSettings",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefaultCurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    DefaultPaymentTermId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DefaultPriceBookId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DefaultCreditClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    DefaultSalesChannelCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    DefaultRiskCategory = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DefaultOverLimitTolerancePercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
                    DefaultVatTreatment = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AllowPartialShipmentDefault = table.Column<bool>(type: "bit", nullable: false),
                    DefaultFreightTerms = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    DefaultIncoterm = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    CreditWarningPercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesTenantSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "UX_SalesTenantSettings_Tenant",
                schema: "sales",
                table: "SalesTenantSettings",
                column: "TenantId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalesTenantSettings",
                schema: "sales");

            migrationBuilder.RenameIndex(
                name: "UX_SalesLookups_Tenant_Category_Code",
                schema: "sales",
                table: "SalesLookups",
                newName: "IX_SalesLookups_TenantId_Category_Code");

            migrationBuilder.CreateIndex(
                name: "IX_SalesLookups_TenantId_Category",
                schema: "sales",
                table: "SalesLookups",
                columns: new[] { "TenantId", "Category" });
        }
    }
}
