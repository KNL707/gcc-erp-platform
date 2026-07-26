using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCampaignSendEngineSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Email",
                schema: "marketing",
                table: "CampaignSegmentMembers",
                type: "nvarchar(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CampaignSendAttempts",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignSendAttempts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSendAttempts_CampaignId_ContactId",
                schema: "marketing",
                table: "CampaignSendAttempts",
                columns: new[] { "CampaignId", "ContactId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSendAttempts_TenantId",
                schema: "marketing",
                table: "CampaignSendAttempts",
                column: "TenantId");

            migrationBuilder.Sql(@"
                                CREATE FUNCTION marketing.fn_TenantAccessPredicate_SendAttempts(@TenantId uniqueidentifier)
                                RETURNS TABLE
                                WITH SCHEMABINDING
                                AS
                                RETURN SELECT 1 AS fn_result
                                WHERE @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier)
                                   OR IS_MEMBER('db_owner') = 1;
            ");

            migrationBuilder.Sql(@"
                                CREATE SECURITY POLICY marketing.CampaignSendAttemptsAccessPolicy
                                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate_SendAttempts(TenantId)
                                    ON marketing.CampaignSendAttempts,
                                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate_SendAttempts(TenantId)
                                    ON marketing.CampaignSendAttempts AFTER INSERT,
                                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate_SendAttempts(TenantId)
                                    ON marketing.CampaignSendAttempts AFTER UPDATE
                                WITH (STATE = ON);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DROP SECURITY POLICY IF EXISTS marketing.CampaignSendAttemptsAccessPolicy;");

            migrationBuilder.Sql(@"DROP FUNCTION IF EXISTS marketing.fn_TenantAccessPredicate_SendAttempts;");

            migrationBuilder.DropTable(
                name: "CampaignSendAttempts",
                schema: "marketing");

            migrationBuilder.DropColumn(
                name: "Email",
                schema: "marketing",
                table: "CampaignSegmentMembers");
        }
    }
}
