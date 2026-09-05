using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantAiConfig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AiEnabled",
                schema: "platform",
                table: "Tenants",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "PreferredAiProvider",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AiEnabled",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PreferredAiProvider",
                schema: "platform",
                table: "Tenants");
        }
    }
}
