using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWhatsAppTemplateFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WhatsAppTemplateBodyParametersJson",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppTemplateLanguageCode",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppTemplateName",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppNumber",
                schema: "marketing",
                table: "CampaignSegmentMembers",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WhatsAppTemplateBodyParametersJson",
                schema: "marketing",
                table: "SingleSendCampaigns");

            migrationBuilder.DropColumn(
                name: "WhatsAppTemplateLanguageCode",
                schema: "marketing",
                table: "SingleSendCampaigns");

            migrationBuilder.DropColumn(
                name: "WhatsAppTemplateName",
                schema: "marketing",
                table: "SingleSendCampaigns");

            migrationBuilder.DropColumn(
                name: "WhatsAppNumber",
                schema: "marketing",
                table: "CampaignSegmentMembers");
        }
    }
}
