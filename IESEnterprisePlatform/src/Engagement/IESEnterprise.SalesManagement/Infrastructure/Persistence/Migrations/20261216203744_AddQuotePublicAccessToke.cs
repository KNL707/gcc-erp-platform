using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuotePublicAccessToke : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PublicAccessToken",
                schema: "sales",
                table: "Quotes",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PublicAccessTokenIssuedAt",
                schema: "sales",
                table: "Quotes",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quotes_PublicAccessToken",
                schema: "sales",
                table: "Quotes",
                column: "PublicAccessToken",
                unique: true,
                filter: "[PublicAccessToken] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Quotes_PublicAccessToken",
                schema: "sales",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "PublicAccessToken",
                schema: "sales",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "PublicAccessTokenIssuedAt",
                schema: "sales",
                table: "Quotes");
        }
    }
}
