using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentNumberingConfig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentNumberingConfigs",
                schema: "enterprise",
                columns: table => new
                {
                    DocumentNumberingConfigId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Prefix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PatternTokens = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Delimiter = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    PaddingDigits = table.Column<int>(type: "int", nullable: false),
                    NextSequenceValue = table.Column<long>(type: "bigint", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentNumberingConfigs", x => x.DocumentNumberingConfigId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentNumberingConfigs_TenantId_DocumentType",
                schema: "enterprise",
                table: "DocumentNumberingConfigs",
                columns: new[] { "TenantId", "DocumentType" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentNumberingConfigs",
                schema: "enterprise");
        }
    }
}
