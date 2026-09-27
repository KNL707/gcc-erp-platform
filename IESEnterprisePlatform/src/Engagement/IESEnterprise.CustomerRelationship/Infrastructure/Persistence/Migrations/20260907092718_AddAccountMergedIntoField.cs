using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountMergedIntoField : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MergedIntoAccountId",
                schema: "crm",
                table: "Accounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_MergedInto",
                schema: "crm",
                table: "Accounts",
                column: "MergedIntoAccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Accounts_MergedInto",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "MergedIntoAccountId",
                schema: "crm",
                table: "Accounts");
        }
    }
}
