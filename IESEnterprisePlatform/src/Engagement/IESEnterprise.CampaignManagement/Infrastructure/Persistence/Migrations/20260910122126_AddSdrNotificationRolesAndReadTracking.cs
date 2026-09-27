using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSdrNotificationRolesAndReadTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TargetRoles",
                schema: "marketing",
                table: "SdrNotifications",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SdrNotificationReads",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SdrNotificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SdrNotificationReads", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SdrNotificationReads_SdrNotificationId_UserId",
                schema: "marketing",
                table: "SdrNotificationReads",
                columns: new[] { "SdrNotificationId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SdrNotificationReads_TenantId_UserId",
                schema: "marketing",
                table: "SdrNotificationReads",
                columns: new[] { "TenantId", "UserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SdrNotificationReads",
                schema: "marketing");

            migrationBuilder.DropColumn(
                name: "TargetRoles",
                schema: "marketing",
                table: "SdrNotifications");
        }
    }
}
