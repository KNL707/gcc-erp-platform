using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductAuditAndCatalogFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductBundles_ParentProductId",
                schema: "sales",
                table: "ProductBundles");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                schema: "sales",
                table: "Products",
                type: "datetimeoffset",
                nullable: false,
                defaultValueSql: "SYSDATETIMEOFFSET()");

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByUserId",
                schema: "sales",
                table: "Products",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastModifiedAt",
                schema: "sales",
                table: "Products",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LastModifiedByUserId",
                schema: "sales",
                table: "Products",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UnitOfMeasure",
                schema: "sales",
                table: "Products",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Each");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "sales",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "WarrantyMonths",
                schema: "sales",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductBundles_ParentProductId",
                schema: "sales",
                table: "ProductBundles",
                column: "ParentProductId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductBundles_ParentProductId",
                schema: "sales",
                table: "ProductBundles");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                schema: "sales",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                schema: "sales",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "LastModifiedAt",
                schema: "sales",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "LastModifiedByUserId",
                schema: "sales",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "UnitOfMeasure",
                schema: "sales",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "sales",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "WarrantyMonths",
                schema: "sales",
                table: "Products");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBundles_ParentProductId",
                schema: "sales",
                table: "ProductBundles",
                column: "ParentProductId");
        }
    }
}
