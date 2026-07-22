using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuoteDiscountTrackingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ListUnitPrice",
                schema: "sales",
                table: "QuoteLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequiredApproverRole",
                schema: "sales",
                table: "QuoteApprovals",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TriggeredByDiscountThreshold",
                schema: "sales",
                table: "QuoteApprovals",
                type: "bit",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ListUnitPrice",
                schema: "sales",
                table: "QuoteLines");

            migrationBuilder.DropColumn(
                name: "RequiredApproverRole",
                schema: "sales",
                table: "QuoteApprovals");

            migrationBuilder.DropColumn(
                name: "TriggeredByDiscountThreshold",
                schema: "sales",
                table: "QuoteApprovals");
        }
    }
}

