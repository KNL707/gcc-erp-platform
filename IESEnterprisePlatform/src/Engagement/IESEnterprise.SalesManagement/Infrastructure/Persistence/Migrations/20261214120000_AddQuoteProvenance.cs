using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// AI provenance on quotes and quote lines (Sprint 4). All columns nullable: existing rows = human / pre-provenance.
    /// Hand-assembled to match SalesDbContextModelSnapshot (no Designer file). If you prefer a tool-generated one,
    /// delete this file, restore the snapshot from git, and run: dotnet ef migrations add AddQuoteProvenance --context SalesDbContext
    /// </summary>
    [DbContext(typeof(SalesDbContext))]
    [Migration("20261214120000_AddQuoteProvenance")]
    public partial class AddQuoteProvenance : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(name: "AiCorrelationId", schema: "sales", table: "Quotes",
                type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<string>(name: "ChangeOrigin", schema: "sales", table: "Quotes",
                type: "nvarchar(32)", maxLength: 32, nullable: true);

            migrationBuilder.AddColumn<Guid>(name: "AiCorrelationId", schema: "sales", table: "QuoteLines",
                type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<string>(name: "ChangeOrigin", schema: "sales", table: "QuoteLines",
                type: "nvarchar(32)", maxLength: 32, nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quotes_Tenant_AiCorrelation",
                schema: "sales",
                table: "Quotes",
                columns: new[] { "TenantId", "AiCorrelationId" },
                filter: "[AiCorrelationId] IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_Quotes_Tenant_AiCorrelation", schema: "sales", table: "Quotes");
            migrationBuilder.DropColumn(name: "AiCorrelationId", schema: "sales", table: "QuoteLines");
            migrationBuilder.DropColumn(name: "ChangeOrigin", schema: "sales", table: "QuoteLines");
            migrationBuilder.DropColumn(name: "AiCorrelationId", schema: "sales", table: "Quotes");
            migrationBuilder.DropColumn(name: "ChangeOrigin", schema: "sales", table: "Quotes");
        }
    }
}
