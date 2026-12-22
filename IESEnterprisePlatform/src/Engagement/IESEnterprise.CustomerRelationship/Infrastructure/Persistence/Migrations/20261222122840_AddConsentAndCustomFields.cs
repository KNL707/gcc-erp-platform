using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConsentAndCustomFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CommunicationConsents",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Channel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LegalBasis = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ChannelAddressNormalized = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CapturedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CapturedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommunicationConsents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationConsents_ChannelAddress",
                schema: "crm",
                table: "CommunicationConsents",
                columns: new[] { "TenantId", "Channel", "ChannelAddressNormalized" });

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationConsents_TenantId",
                schema: "crm",
                table: "CommunicationConsents",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationConsents_TenantId_SubjectType_SubjectId",
                schema: "crm",
                table: "CommunicationConsents",
                columns: new[] { "TenantId", "SubjectType", "SubjectId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommunicationConsents",
                schema: "crm");
        }
    }
}
