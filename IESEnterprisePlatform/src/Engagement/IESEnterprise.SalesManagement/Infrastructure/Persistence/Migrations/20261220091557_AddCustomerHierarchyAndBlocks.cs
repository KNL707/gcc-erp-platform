using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerHierarchyAndBlocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BillingBlock",
                schema: "sales",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CommercialBlockReason",
                schema: "sales",
                table: "Customers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DeliveryBlock",
                schema: "sales",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "OrderBlock",
                schema: "sales",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentCustomerId",
                schema: "sales",
                table: "Customers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_ParentCustomerId",
                schema: "sales",
                table: "Customers",
                column: "ParentCustomerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Customers_ParentCustomerId",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "BillingBlock",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CommercialBlockReason",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "DeliveryBlock",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "OrderBlock",
                schema: "sales",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "ParentCustomerId",
                schema: "sales",
                table: "Customers");
        }
    }
}
