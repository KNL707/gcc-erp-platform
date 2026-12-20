using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContractCallOffLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SalesContractId",
                schema: "sales",
                table: "SalesOrders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContractCallOffEntries",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntryType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContractCallOffEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContractCallOffEntries_TenantId",
                schema: "sales",
                table: "ContractCallOffEntries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ContractCallOffEntries_TenantId_SalesContractId",
                schema: "sales",
                table: "ContractCallOffEntries",
                columns: new[] { "TenantId", "SalesContractId" });

            migrationBuilder.CreateIndex(
                name: "IX_ContractCallOffEntries_TenantId_SalesOrderId",
                schema: "sales",
                table: "ContractCallOffEntries",
                columns: new[] { "TenantId", "SalesOrderId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContractCallOffEntries",
                schema: "sales");

            migrationBuilder.DropColumn(
                name: "SalesContractId",
                schema: "sales",
                table: "SalesOrders");
        }
    }
}
