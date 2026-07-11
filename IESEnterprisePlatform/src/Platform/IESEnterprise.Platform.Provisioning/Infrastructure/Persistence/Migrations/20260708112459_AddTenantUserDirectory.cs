using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantUserDirectory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenantUserDirectoryEntries",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantSlug = table.Column<string>(type: "nvarchar(63)", maxLength: 63, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantUserDirectoryEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantUserDirectoryEntries_Email",
                schema: "platform",
                table: "TenantUserDirectoryEntries",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "UX_TenantUserDirectoryEntries_Email_TenantId",
                schema: "platform",
                table: "TenantUserDirectoryEntries",
                columns: new[] { "Email", "TenantId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantUserDirectoryEntries",
                schema: "platform");
        }
    }
}
