using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPipelineReadinessAndLikelihood : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PurchaseLikelihood",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReadinessScore",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PurchaseLikelihood",
                schema: "sales",
                table: "SalesPipelineEntries");

            migrationBuilder.DropColumn(
                name: "ReadinessScore",
                schema: "sales",
                table: "SalesPipelineEntries");
        }
    }
}
