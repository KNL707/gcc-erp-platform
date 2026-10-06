using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPipelineForecastColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClosedAt",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyAtClose",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExpectedCloseDate",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerName",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValueAtClose",
                schema: "sales",
                table: "SalesPipelineEntries",
                type: "decimal(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClosedAt",
                schema: "sales",
                table: "SalesPipelineEntries");

            migrationBuilder.DropColumn(
                name: "Currency",
                schema: "sales",
                table: "SalesPipelineEntries");

            migrationBuilder.DropColumn(
                name: "CurrencyAtClose",
                schema: "sales",
                table: "SalesPipelineEntries");

            migrationBuilder.DropColumn(
                name: "ExpectedCloseDate",
                schema: "sales",
                table: "SalesPipelineEntries");

            migrationBuilder.DropColumn(
                name: "OwnerName",
                schema: "sales",
                table: "SalesPipelineEntries");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                schema: "sales",
                table: "SalesPipelineEntries");

            migrationBuilder.DropColumn(
                name: "ValueAtClose",
                schema: "sales",
                table: "SalesPipelineEntries");
        }
    }
}
