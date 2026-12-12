using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FixOpportunityProvenanceColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AiCorrelationId",
                schema: "crm",
                table: "Opportunities",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangeOrigin",
                schema: "crm",
                table: "Opportunities",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ChangeOrigin",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_Tenant_AiCorrelation",
                schema: "crm",
                table: "Opportunities",
                columns: new[] { "TenantId", "AiCorrelationId" },
                filter: "[AiCorrelationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_Tenant_AiCorrelation",
                schema: "crm",
                table: "Leads",
                columns: new[] { "TenantId", "AiCorrelationId" },
                filter: "[AiCorrelationId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Opportunities_Tenant_AiCorrelation",
                schema: "crm",
                table: "Opportunities");

            migrationBuilder.DropIndex(
                name: "IX_Leads_Tenant_AiCorrelation",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "AiCorrelationId",
                schema: "crm",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "ChangeOrigin",
                schema: "crm",
                table: "Opportunities");

            migrationBuilder.AlterColumn<string>(
                name: "ChangeOrigin",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32,
                oldNullable: true);
        }
    }
}
