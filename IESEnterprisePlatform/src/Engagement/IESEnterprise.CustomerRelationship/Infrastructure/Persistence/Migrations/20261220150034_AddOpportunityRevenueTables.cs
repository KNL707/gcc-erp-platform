using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOpportunityRevenueTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OpportunityLines",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityLines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityRevenueSchedule",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ScheduleDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityRevenueSchedule", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityRevenueSplits",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserDisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PercentShare = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityRevenueSplits", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityLines_TenantId",
                schema: "crm",
                table: "OpportunityLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityLines_TenantId_OpportunityId",
                schema: "crm",
                table: "OpportunityLines",
                columns: new[] { "TenantId", "OpportunityId" });

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityRevenueSchedule_TenantId",
                schema: "crm",
                table: "OpportunityRevenueSchedule",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityRevenueSchedule_TenantId_OpportunityId_ScheduleDate",
                schema: "crm",
                table: "OpportunityRevenueSchedule",
                columns: new[] { "TenantId", "OpportunityId", "ScheduleDate" });

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityRevenueSplits_TenantId",
                schema: "crm",
                table: "OpportunityRevenueSplits",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityRevenueSplits_TenantId_OpportunityId",
                schema: "crm",
                table: "OpportunityRevenueSplits",
                columns: new[] { "TenantId", "OpportunityId" });

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityRevenueSplits_TenantId_OpportunityId_UserId",
                schema: "crm",
                table: "OpportunityRevenueSplits",
                columns: new[] { "TenantId", "OpportunityId", "UserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OpportunityLines",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "OpportunityRevenueSchedule",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "OpportunityRevenueSplits",
                schema: "crm");
        }
    }
}
