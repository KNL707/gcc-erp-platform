using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountProfileCm2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccountSource",
                schema: "crm",
                table: "Accounts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccountTier",
                schema: "crm",
                table: "Accounts",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<decimal>(
                name: "AnnualRevenueAmount",
                schema: "crm",
                table: "Accounts",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AnnualRevenueAsOfYear",
                schema: "crm",
                table: "Accounts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnnualRevenueCurrency",
                schema: "crm",
                table: "Accounts",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnnualRevenueSource",
                schema: "crm",
                table: "Accounts",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByUserId",
                schema: "crm",
                table: "Accounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmployeeBand",
                schema: "crm",
                table: "Accounts",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<int>(
                name: "EstablishedYear",
                schema: "crm",
                table: "Accounts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IsicCode",
                schema: "crm",
                table: "Accounts",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastActivityAt",
                schema: "crm",
                table: "Accounts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LastModifiedByUserId",
                schema: "crm",
                table: "Accounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegalForm",
                schema: "crm",
                table: "Accounts",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                schema: "crm",
                table: "Accounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnershipType",
                schema: "crm",
                table: "Accounts",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<int>(
                name: "Roles",
                schema: "crm",
                table: "Accounts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesTerritoryId",
                schema: "crm",
                table: "Accounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AccountIdentifiers",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdentifierType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IssuingAuthority = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    EmirateOrRegion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountIdentifiers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_SalesTerritoryId",
                schema: "crm",
                table: "Accounts",
                column: "SalesTerritoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_Tenant_Owner",
                schema: "crm",
                table: "Accounts",
                columns: new[] { "TenantId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountIdentifiers_Tenant_Account",
                schema: "crm",
                table: "AccountIdentifiers",
                columns: new[] { "TenantId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountIdentifiers_Tenant_Type_Value",
                schema: "crm",
                table: "AccountIdentifiers",
                columns: new[] { "TenantId", "IdentifierType", "Value" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountIdentifiers",
                schema: "crm");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_SalesTerritoryId",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_Tenant_Owner",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "AccountSource",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "AccountTier",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "AnnualRevenueAmount",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "AnnualRevenueAsOfYear",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "AnnualRevenueCurrency",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "AnnualRevenueSource",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "EmployeeBand",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "EstablishedYear",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "IsicCode",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "LastActivityAt",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "LastModifiedByUserId",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "LegalForm",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "OwnershipType",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Roles",
                schema: "crm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "SalesTerritoryId",
                schema: "crm",
                table: "Accounts");
        }
    }
}
