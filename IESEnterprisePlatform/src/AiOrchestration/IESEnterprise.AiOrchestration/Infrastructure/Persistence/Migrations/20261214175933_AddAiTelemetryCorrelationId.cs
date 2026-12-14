using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiTelemetryCorrelationId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AiCorrelationId",
                schema: "aiorch",
                table: "AiTelemetryEvents",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiTelemetryEvents_TenantId_AiCorrelationId",
                schema: "aiorch",
                table: "AiTelemetryEvents",
                columns: new[] { "TenantId", "AiCorrelationId" },
                filter: "[AiCorrelationId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AiTelemetryEvents_TenantId_AiCorrelationId",
                schema: "aiorch",
                table: "AiTelemetryEvents");

            migrationBuilder.DropColumn(
                name: "AiCorrelationId",
                schema: "aiorch",
                table: "AiTelemetryEvents");
        }
    }
}
