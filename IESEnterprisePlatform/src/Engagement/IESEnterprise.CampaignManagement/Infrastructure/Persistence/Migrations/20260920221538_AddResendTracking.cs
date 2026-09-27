using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddResendTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BounceReason",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BouncedAt",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClickCount",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClickedAt",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ComplainedAt",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeliveredAt",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastClickUrl",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastClickedAt",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderMessageId",
                schema: "marketing",
                table: "CampaignSendAttempts",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "WhatsAppNumber",
                schema: "marketing",
                table: "CampaignSegmentMembers",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "CampaignSendEvents",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SendAttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderEventId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LinkUrl = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignSendEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSendAttempts_ProviderMessageId",
                schema: "marketing",
                table: "CampaignSendAttempts",
                column: "ProviderMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSendEvents_ProviderEventId",
                schema: "marketing",
                table: "CampaignSendEvents",
                column: "ProviderEventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSendEvents_SendAttemptId",
                schema: "marketing",
                table: "CampaignSendEvents",
                column: "SendAttemptId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSendEvents_TenantId",
                schema: "marketing",
                table: "CampaignSendEvents",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignSendEvents",
                schema: "marketing");

            migrationBuilder.DropIndex(
                name: "IX_CampaignSendAttempts_ProviderMessageId",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "BounceReason",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "BouncedAt",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "ClickCount",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "ClickedAt",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "ComplainedAt",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "DeliveredAt",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "LastClickUrl",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "LastClickedAt",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.DropColumn(
                name: "ProviderMessageId",
                schema: "marketing",
                table: "CampaignSendAttempts");

            migrationBuilder.AlterColumn<string>(
                name: "WhatsAppNumber",
                schema: "marketing",
                table: "CampaignSegmentMembers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30,
                oldNullable: true);
        }
    }
}
