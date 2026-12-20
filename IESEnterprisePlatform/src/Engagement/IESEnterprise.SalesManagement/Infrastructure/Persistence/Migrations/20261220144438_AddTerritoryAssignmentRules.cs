using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTerritoryAssignmentRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TerritoryAssignmentRules",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    MatchCountry = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MatchCity = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MatchCompanyContains = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TargetSalesTerritoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefaultOwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TerritoryAssignmentRules", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TerritoryAssignmentRules_TenantId",
                schema: "sales",
                table: "TerritoryAssignmentRules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TerritoryAssignmentRules_TenantId_BusinessUnitId_Priority",
                schema: "sales",
                table: "TerritoryAssignmentRules",
                columns: new[] { "TenantId", "BusinessUnitId", "Priority" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TerritoryAssignmentRules",
                schema: "sales");
        }
    }
}
