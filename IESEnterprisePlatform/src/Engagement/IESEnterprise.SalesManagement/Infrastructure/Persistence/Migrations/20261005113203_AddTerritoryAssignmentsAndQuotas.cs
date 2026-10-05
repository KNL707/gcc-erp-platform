using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTerritoryAssignmentsAndQuotas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            

            migrationBuilder.CreateTable(
                name: "SalesQuotas",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesQuotas", x => x.Id);
                });

            
            migrationBuilder.CreateTable(
                name: "TerritoryAccountAssignments",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TerritoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TerritoryAccountAssignments", x => x.Id);
                });

            
            migrationBuilder.CreateIndex(
                name: "IX_SalesQuotas_TenantId",
                schema: "sales",
                table: "SalesQuotas",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesQuotas_TenantId_SubjectType_SubjectId_PeriodType_PeriodStart",
                schema: "sales",
                table: "SalesQuotas",
                columns: new[] { "TenantId", "SubjectType", "SubjectId", "PeriodType", "PeriodStart" },
                unique: true);

            
            migrationBuilder.CreateIndex(
                name: "IX_TerritoryAccountAssignments_TenantId",
                schema: "sales",
                table: "TerritoryAccountAssignments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TerritoryAccountAssignments_TenantId_AccountId_EffectiveFrom",
                schema: "sales",
                table: "TerritoryAccountAssignments",
                columns: new[] { "TenantId", "AccountId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_TerritoryAccountAssignments_TenantId_TerritoryId",
                schema: "sales",
                table: "TerritoryAccountAssignments",
                columns: new[] { "TenantId", "TerritoryId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            
            migrationBuilder.DropTable(
                name: "SalesQuotas",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "TerritoryAccountAssignments",
                schema: "sales");
        }
    }
}
