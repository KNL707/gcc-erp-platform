using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiTelemetryEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiTelemetryEvents",
                schema: "aiorch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FeatureKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PromptTokens = table.Column<int>(type: "int", nullable: true),
                    CompletionTokens = table.Column<int>(type: "int", nullable: true),
                    TotalTokens = table.Column<int>(type: "int", nullable: true),
                    LatencyMs = table.Column<int>(type: "int", nullable: false),
                    Succeeded = table.Column<bool>(type: "bit", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Feedback = table.Column<int>(type: "int", nullable: false),
                    FeedbackNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FeedbackAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiTelemetryEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiTelemetryEvents_OccurredAtUtc",
                schema: "aiorch",
                table: "AiTelemetryEvents",
                column: "OccurredAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AiTelemetryEvents_TenantId_FeatureKey_OccurredAtUtc",
                schema: "aiorch",
                table: "AiTelemetryEvents",
                columns: new[] { "TenantId", "FeatureKey", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AiTelemetryEvents_TenantId_Feedback",
                schema: "aiorch",
                table: "AiTelemetryEvents",
                columns: new[] { "TenantId", "Feedback" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiTelemetryEvents",
                schema: "aiorch");
        }
    }
}