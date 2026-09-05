using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAiOrchestrationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "aiorch");

            migrationBuilder.CreateTable(
                name: "AiWorkflowRuns",
                schema: "aiorch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Goal = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiWorkflowRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AiWorkflowSteps",
                schema: "aiorch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SequenceOrder = table.Column<int>(type: "int", nullable: false),
                    ToolName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ArgsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Rationale = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AiWorkflowRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiWorkflowSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiWorkflowSteps_AiWorkflowRuns_AiWorkflowRunId",
                        column: x => x.AiWorkflowRunId,
                        principalSchema: "aiorch",
                        principalTable: "AiWorkflowRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiWorkflowRuns_TenantId",
                schema: "aiorch",
                table: "AiWorkflowRuns",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AiWorkflowRuns_TenantId_RequestedByUserId_Status",
                schema: "aiorch",
                table: "AiWorkflowRuns",
                columns: new[] { "TenantId", "RequestedByUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AiWorkflowSteps_AiWorkflowRunId",
                schema: "aiorch",
                table: "AiWorkflowSteps",
                column: "AiWorkflowRunId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiWorkflowSteps",
                schema: "aiorch");

            migrationBuilder.DropTable(
                name: "AiWorkflowRuns",
                schema: "aiorch");
        }
    }
}
