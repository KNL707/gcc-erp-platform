using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityRelatedTypesAndSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "RelatedEntityType",
                schema: "activitylog",
                table: "Activities",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<string>(
                name: "ExternalSyncId",
                schema: "activitylog",
                table: "Activities",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalSyncProvider",
                schema: "activitylog",
                table: "Activities",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExternalSyncedAt",
                schema: "activitylog",
                table: "Activities",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExternalSyncId",
                schema: "activitylog",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "ExternalSyncProvider",
                schema: "activitylog",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "ExternalSyncedAt",
                schema: "activitylog",
                table: "Activities");

            migrationBuilder.AlterColumn<string>(
                name: "RelatedEntityType",
                schema: "activitylog",
                table: "Activities",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);
        }
    }
}
