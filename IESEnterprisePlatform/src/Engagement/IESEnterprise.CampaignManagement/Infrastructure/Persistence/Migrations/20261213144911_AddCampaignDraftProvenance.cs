using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCampaignDraftProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AiCorrelationId",
                schema: "marketing",
                table: "WorkflowCampaigns",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangeOrigin",
                schema: "marketing",
                table: "WorkflowCampaigns",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AiCorrelationId",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangeOrigin",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AiCorrelationId",
                schema: "marketing",
                table: "EmailTemplates",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangeOrigin",
                schema: "marketing",
                table: "EmailTemplates",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AiCorrelationId",
                schema: "marketing",
                table: "CampaignSegments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangeOrigin",
                schema: "marketing",
                table: "CampaignSegments",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProvenanceJson",
                schema: "marketing",
                table: "CampaignOutboxMessages",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowCampaigns_Tenant_AiCorrelation",
                schema: "marketing",
                table: "WorkflowCampaigns",
                columns: new[] { "TenantId", "AiCorrelationId" },
                filter: "[AiCorrelationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SingleSendCampaigns_Tenant_AiCorrelation",
                schema: "marketing",
                table: "SingleSendCampaigns",
                columns: new[] { "TenantId", "AiCorrelationId" },
                filter: "[AiCorrelationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EmailTemplates_Tenant_AiCorrelation",
                schema: "marketing",
                table: "EmailTemplates",
                columns: new[] { "TenantId", "AiCorrelationId" },
                filter: "[AiCorrelationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSegments_Tenant_AiCorrelation",
                schema: "marketing",
                table: "CampaignSegments",
                columns: new[] { "TenantId", "AiCorrelationId" },
                filter: "[AiCorrelationId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkflowCampaigns_Tenant_AiCorrelation",
                schema: "marketing",
                table: "WorkflowCampaigns");

            migrationBuilder.DropIndex(
                name: "IX_SingleSendCampaigns_Tenant_AiCorrelation",
                schema: "marketing",
                table: "SingleSendCampaigns");

            migrationBuilder.DropIndex(
                name: "IX_EmailTemplates_Tenant_AiCorrelation",
                schema: "marketing",
                table: "EmailTemplates");

            migrationBuilder.DropIndex(
                name: "IX_CampaignSegments_Tenant_AiCorrelation",
                schema: "marketing",
                table: "CampaignSegments");

            migrationBuilder.DropColumn(
                name: "AiCorrelationId",
                schema: "marketing",
                table: "WorkflowCampaigns");

            migrationBuilder.DropColumn(
                name: "ChangeOrigin",
                schema: "marketing",
                table: "WorkflowCampaigns");

            migrationBuilder.DropColumn(
                name: "AiCorrelationId",
                schema: "marketing",
                table: "SingleSendCampaigns");

            migrationBuilder.DropColumn(
                name: "ChangeOrigin",
                schema: "marketing",
                table: "SingleSendCampaigns");

            migrationBuilder.DropColumn(
                name: "AiCorrelationId",
                schema: "marketing",
                table: "EmailTemplates");

            migrationBuilder.DropColumn(
                name: "ChangeOrigin",
                schema: "marketing",
                table: "EmailTemplates");

            migrationBuilder.DropColumn(
                name: "AiCorrelationId",
                schema: "marketing",
                table: "CampaignSegments");

            migrationBuilder.DropColumn(
                name: "ChangeOrigin",
                schema: "marketing",
                table: "CampaignSegments");

            migrationBuilder.DropColumn(
                name: "ProvenanceJson",
                schema: "marketing",
                table: "CampaignOutboxMessages");
        }
    }
}
