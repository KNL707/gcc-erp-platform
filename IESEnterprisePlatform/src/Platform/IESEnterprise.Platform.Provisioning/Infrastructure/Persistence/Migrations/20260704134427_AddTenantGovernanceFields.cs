using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantGovernanceFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BillingCostCenter",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BillingId",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomDomain",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(253)",
                maxLength: 253,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HostingRegion",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Quota_ApiRateLimitPerMinute",
                schema: "platform",
                table: "Tenants",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Quota_MaxUsers",
                schema: "platform",
                table: "Tenants",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Quota_StorageLimitGB",
                schema: "platform",
                table: "Tenants",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sso_ClientId",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sso_ClientSecretRef",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sso_MetadataUrl",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sso_ProviderType",
                schema: "platform",
                table: "Tenants",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Tenants_CustomDomain",
                schema: "platform",
                table: "Tenants",
                column: "CustomDomain",
                unique: true,
                filter: "[CustomDomain] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Tenants_CustomDomain",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "BillingCostCenter",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "BillingId",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "CustomDomain",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "HostingRegion",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Quota_ApiRateLimitPerMinute",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Quota_MaxUsers",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Quota_StorageLimitGB",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Sso_ClientId",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Sso_ClientSecretRef",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Sso_MetadataUrl",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Sso_ProviderType",
                schema: "platform",
                table: "Tenants");
        }
    }
}
