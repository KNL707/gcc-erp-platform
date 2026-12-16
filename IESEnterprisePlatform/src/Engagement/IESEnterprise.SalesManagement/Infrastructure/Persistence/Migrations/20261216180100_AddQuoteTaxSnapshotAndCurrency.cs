using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddQuoteTaxSnapshotAndCurrency : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "BaseCurrencyCode",
            schema: "sales",
            table: "Quotes",
            type: "nvarchar(3)",
            maxLength: 3,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "ExchangeRate",
            schema: "sales",
            table: "Quotes",
            type: "decimal(18,8)",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "TaxRate",
            schema: "sales",
            table: "QuoteLines",
            type: "decimal(9,4)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TaxJurisdiction",
            schema: "sales",
            table: "QuoteLines",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TaxVatCategory",
            schema: "sales",
            table: "QuoteLines",
            type: "nvarchar(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "TaxIsInclusive",
            schema: "sales",
            table: "QuoteLines",
            type: "bit",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TaxRoundingMethod",
            schema: "sales",
            table: "QuoteLines",
            type: "nvarchar(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "TaxAmount",
            schema: "sales",
            table: "QuoteLines",
            type: "decimal(18,4)",
            nullable: true);

        // QuoteLines.UnitPrice / ListUnitPrice already decimal(18,4) on main.
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "BaseCurrencyCode", schema: "sales", table: "Quotes");
        migrationBuilder.DropColumn(name: "ExchangeRate", schema: "sales", table: "Quotes");
        migrationBuilder.DropColumn(name: "TaxRate", schema: "sales", table: "QuoteLines");
        migrationBuilder.DropColumn(name: "TaxJurisdiction", schema: "sales", table: "QuoteLines");
        migrationBuilder.DropColumn(name: "TaxVatCategory", schema: "sales", table: "QuoteLines");
        migrationBuilder.DropColumn(name: "TaxIsInclusive", schema: "sales", table: "QuoteLines");
        migrationBuilder.DropColumn(name: "TaxRoundingMethod", schema: "sales", table: "QuoteLines");
        migrationBuilder.DropColumn(name: "TaxAmount", schema: "sales", table: "QuoteLines");
    }
}
