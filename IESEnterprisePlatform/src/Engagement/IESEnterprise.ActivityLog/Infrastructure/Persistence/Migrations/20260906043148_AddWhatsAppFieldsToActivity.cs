using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWhatsAppFieldsToActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeliveryStatus",
                schema: "activitylog",
                table: "Activities",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Direction",
                schema: "activitylog",
                table: "Activities",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderMessageId",
                schema: "activitylog",
                table: "Activities",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppNumber",
                schema: "activitylog",
                table: "Activities",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Activities_ProviderMessageId",
                schema: "activitylog",
                table: "Activities",
                column: "ProviderMessageId",
                filter: "[ProviderMessageId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Activities_ProviderMessageId",
                schema: "activitylog",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "DeliveryStatus",
                schema: "activitylog",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "Direction",
                schema: "activitylog",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "ProviderMessageId",
                schema: "activitylog",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "WhatsAppNumber",
                schema: "activitylog",
                table: "Activities");
        }
    }
}
