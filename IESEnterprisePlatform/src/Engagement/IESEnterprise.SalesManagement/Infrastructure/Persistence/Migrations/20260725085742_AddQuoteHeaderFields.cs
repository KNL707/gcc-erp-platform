using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuoteHeaderFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                schema: "sales",
                table: "Quotes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AdditionalDiscountPercent",
                schema: "sales",
                table: "Quotes",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ContactId",
                schema: "sales",
                table: "Quotes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MarkupPercent",
                schema: "sales",
                table: "Quotes",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesRepUserId",
                schema: "sales",
                table: "Quotes",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccountId",
                schema: "sales",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "AdditionalDiscountPercent",
                schema: "sales",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "ContactId",
                schema: "sales",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "MarkupPercent",
                schema: "sales",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "SalesRepUserId",
                schema: "sales",
                table: "Quotes");
        }
    }
}
