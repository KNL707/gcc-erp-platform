using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Migrations;

/// <summary>
/// P7-01 / P7-05: AutonomyEnabled defaults <c>false</c> so background AI cannot run until a tenant opts in.
/// </summary>
public partial class AddTenantAutonomyConfig : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "AutonomyEnabled",
            schema: "platform",
            table: "Tenants",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "AutonomyAllowedActions",
            schema: "platform",
            table: "Tenants",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AutonomyEnabled",
            schema: "platform",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "AutonomyAllowedActions",
            schema: "platform",
            table: "Tenants");
    }
}
