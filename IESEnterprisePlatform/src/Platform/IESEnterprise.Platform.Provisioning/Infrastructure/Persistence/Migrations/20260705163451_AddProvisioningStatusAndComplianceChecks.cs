using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProvisioningStatusAndComplianceChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProvisioningStatus",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TenantComplianceChecks",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CheckedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantComplianceChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantComplianceChecks_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "platform",
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_ProvisioningStatus",
                schema: "platform",
                table: "Tenants",
                column: "ProvisioningStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TenantComplianceChecks_TenantId",
                schema: "platform",
                table: "TenantComplianceChecks",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantComplianceChecks",
                schema: "platform");

            migrationBuilder.DropIndex(
                name: "IX_Tenants_ProvisioningStatus",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "ProvisioningStatus",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                schema: "platform",
                table: "Tenants");
        }
    }
}
