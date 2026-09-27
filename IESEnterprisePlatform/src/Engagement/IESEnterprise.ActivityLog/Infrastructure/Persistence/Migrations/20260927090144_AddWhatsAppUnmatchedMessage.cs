using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWhatsAppUnmatchedMessage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WhatsAppUnmatchedMessages_Tenant_Status",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages");

            migrationBuilder.RenameColumn(
                name: "Status",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages",
                newName: "IsResolved");

            migrationBuilder.AddColumn<Guid>(
                name: "BusinessUnitId",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "IsDismissed",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppUnmatchedMessages_Tenant_Status",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages",
                columns: new[] { "TenantId", "IsResolved", "IsDismissed" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WhatsAppUnmatchedMessages_Tenant_Status",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages");

            migrationBuilder.DropColumn(
                name: "BusinessUnitId",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages");

            migrationBuilder.DropColumn(
                name: "IsDismissed",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages");

            migrationBuilder.RenameColumn(
                name: "IsResolved",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages",
                newName: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppUnmatchedMessages_Tenant_Status",
                schema: "activitylog",
                table: "WhatsAppUnmatchedMessages",
                columns: new[] { "TenantId", "Status" });
        }
    }
}
