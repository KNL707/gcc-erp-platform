using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCampaignSendAttemptOpenTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastOpenedAt",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OpenCount",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OpenedAt",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastOpenedAt",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "OpenCount",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "OpenedAt",
                schema: "marketing",
                table: "CampaignSendAttempts");
        }
    }
}
