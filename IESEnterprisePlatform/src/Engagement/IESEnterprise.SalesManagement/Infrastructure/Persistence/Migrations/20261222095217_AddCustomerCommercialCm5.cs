using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerCommercialCm5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowPartialShipment",
                schema: "sales",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CreditClassCode",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CreditHold",
                schema: "sales",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreditHoldPlacedAt",
                schema: "sales",
                table: "Customers",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreditHoldPlacedByUserId",
                schema: "sales",
                table: "Customers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreditHoldReason",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DefaultPaymentTermId",
                schema: "sales",
                table: "Customers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DefaultPriceBookId",
                schema: "sales",
                table: "Customers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FreightTerms",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Incoterm",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IncotermPlace",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceDeliveryMethod",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OverLimitTolerancePercent",
                schema: "sales",
                table: "Customers",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RiskCategory",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<string>(
                name: "RiskReason",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SalesChannelCode",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CustomerCreditLimitHistory",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousLimit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    NewLimit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    OverLimitTolerancePercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
                    ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveTo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerCreditLimitHistory", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditLimitHistory_Tenant_Customer",
                schema: "sales",
                table: "CustomerCreditLimitHistory",
                columns: new[] { "TenantId", "CustomerId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerCreditLimitHistory",
                schema: "sales");

            migrationBuilder.DropColumn(
                name: "AllowPartialShipment",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CreditClassCode",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CreditHold",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CreditHoldPlacedAt",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CreditHoldPlacedByUserId",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CreditHoldReason",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "DefaultPaymentTermId",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "DefaultPriceBookId",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "FreightTerms",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "Incoterm",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "IncotermPlace",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "InvoiceDeliveryMethod",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "OverLimitTolerancePercent",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "RiskCategory",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "RiskReason",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "SalesChannelCode",
                schema: "sales",
                table: "Customers");
        }
    }
}
