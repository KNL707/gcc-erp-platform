using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompetitorsAndOpportunityLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Competitors",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Website = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Competitors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityCompetitors",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompetitorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Strength = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityCompetitors", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Competitors_TenantId",
                schema: "crm",
                table: "Competitors",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Competitors_TenantId_BusinessUnitId",
                schema: "crm",
                table: "Competitors",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_Competitors_TenantId_BusinessUnitId_Name",
                schema: "crm",
                table: "Competitors",
                columns: new[] { "TenantId", "BusinessUnitId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityCompetitors_TenantId",
                schema: "crm",
                table: "OpportunityCompetitors",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityCompetitors_TenantId_OpportunityId",
                schema: "crm",
                table: "OpportunityCompetitors",
                columns: new[] { "TenantId", "OpportunityId" });

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityCompetitors_TenantId_OpportunityId_CompetitorId",
                schema: "crm",
                table: "OpportunityCompetitors",
                columns: new[] { "TenantId", "OpportunityId", "CompetitorId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Competitors",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "OpportunityCompetitors",
                schema: "crm");
        }
    }
}
