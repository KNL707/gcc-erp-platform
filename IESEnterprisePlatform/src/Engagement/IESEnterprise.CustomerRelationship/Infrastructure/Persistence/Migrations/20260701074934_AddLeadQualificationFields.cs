using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLeadQualificationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PurchaseLikelihood",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReadinessScore",
                schema: "crm",
                table: "Leads",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PurchaseLikelihood",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "ReadinessScore",
                schema: "crm",
                table: "Leads");
        }
    }
}
