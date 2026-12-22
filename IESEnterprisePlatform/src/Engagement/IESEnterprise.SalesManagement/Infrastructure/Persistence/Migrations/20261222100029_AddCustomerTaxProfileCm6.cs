using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerTaxProfileCm6 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "VatTreatment",
                schema: "sales",
                table: "Customers",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VatTreatment",
                schema: "sales",
                table: "Customers");
        }
    }
}
