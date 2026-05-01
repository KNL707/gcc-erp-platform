using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.FinancialLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialLedgerSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ledger");

            migrationBuilder.CreateTable(
                name: "ChartsOfAccounts",
                schema: "ledger",
                columns: table => new
                {
                    ChartOfAccountsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsLocked = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LockedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChartsOfAccounts", x => x.ChartOfAccountsId);
                });

            migrationBuilder.CreateTable(
                name: "PrimaryLedgers",
                schema: "ledger",
                columns: table => new
                {
                    LedgerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegalEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ChartOfAccountsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    FiscalCalendar = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AccountingMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsOpen = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    OpenedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrimaryLedgers", x => x.LedgerId);
                });

            migrationBuilder.CreateTable(
                name: "AccountSegments",
                schema: "ledger",
                columns: table => new
                {
                    AccountSegmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChartOfAccountsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountSegments", x => new { x.ChartOfAccountsId, x.AccountSegmentId });
                    table.ForeignKey(
                        name: "FK_AccountSegments_ChartsOfAccounts_ChartOfAccountsId",
                        column: x => x.ChartOfAccountsId,
                        principalSchema: "ledger",
                        principalTable: "ChartsOfAccounts",
                        principalColumn: "ChartOfAccountsId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountSegments_Label_Order",
                schema: "ledger",
                table: "AccountSegments",
                columns: new[] { "Label", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ChartsOfAccounts_TenantId",
                schema: "ledger",
                table: "ChartsOfAccounts",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "UX_PrimaryLedgers_Tenant_LegalEntity",
                schema: "ledger",
                table: "PrimaryLedgers",
                columns: new[] { "TenantId", "LegalEntityId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountSegments",
                schema: "ledger");

            migrationBuilder.DropTable(
                name: "PrimaryLedgers",
                schema: "ledger");

            migrationBuilder.DropTable(
                name: "ChartsOfAccounts",
                schema: "ledger");
        }
    }
}
