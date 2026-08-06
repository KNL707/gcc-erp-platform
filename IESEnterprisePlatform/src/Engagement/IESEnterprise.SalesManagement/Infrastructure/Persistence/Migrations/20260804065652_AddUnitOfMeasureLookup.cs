using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUnitOfMeasureLookup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductTags_ProductId_TagId",
                schema: "sales",
                table: "ProductTags");

            migrationBuilder.AddColumn<Guid>(
                name: "UnitOfMeasureId",
                schema: "sales",
                table: "Products",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "UnitsOfMeasure",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitsOfMeasure", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UnitsOfMeasure_TenantId_Name",
                schema: "sales",
                table: "UnitsOfMeasure",
                columns: new[] { "TenantId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UnitsOfMeasure",
                schema: "sales");

            migrationBuilder.DropColumn(
                name: "UnitOfMeasureId",
                schema: "sales",
                table: "Products");

            migrationBuilder.CreateIndex(
                name: "IX_ProductTags_ProductId_TagId",
                schema: "sales",
                table: "ProductTags",
                columns: new[] { "ProductId", "TagId" },
                unique: true);
        }
    }
}
