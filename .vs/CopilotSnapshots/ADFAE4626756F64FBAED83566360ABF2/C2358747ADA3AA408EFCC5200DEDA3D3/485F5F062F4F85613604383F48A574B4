using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChannelToSingleSendCampaign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Channel",
                schema: "marketing",
                table: "SingleSendCampaigns");

            migrationBuilder.AddColumn<string>(
                name: "Channel",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Email");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Channel",
                schema: "marketing",
                table: "SingleSendCampaigns");

            migrationBuilder.AddColumn<int>(
                name: "Channel",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }
    }
}
