using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusinessUnitIsPrimary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPrimary",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_TenantId",
                schema: "enterprise",
                table: "BusinessUnits",
                column: "TenantId",
                unique: true,
                filter: "[IsPrimary] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_TenantId",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.DropColumn(
                name: "IsPrimary",
                schema: "enterprise",
                table: "BusinessUnits");
        }
    }
}
