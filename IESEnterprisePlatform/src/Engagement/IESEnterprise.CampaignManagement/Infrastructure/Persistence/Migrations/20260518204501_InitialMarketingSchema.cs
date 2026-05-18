using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialMarketingSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "marketing");

            migrationBuilder.CreateTable(
                name: "CampaignEnrollments",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowCampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CurrentStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EnrolledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignEnrollments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CampaignResponses",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResponseType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignResponses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CampaignSegments",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ExternalReferenceId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignSegments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SingleSendCampaigns",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsAbTest = table.Column<bool>(type: "bit", nullable: false),
                    VariantATemplateId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    VariantASplitRatio = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    VariantALabel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VariantBTemplateId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    VariantBSplitRatio = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    VariantBLabel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WinningLabel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SegmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SingleSendCampaigns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowCampaigns",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BudgetAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    BudgetCurrency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    SegmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowCampaigns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CampaignSteps",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StepOrder = table.Column<int>(type: "int", nullable: false),
                    ActionData = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    WorkflowCampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignSteps_WorkflowCampaigns_WorkflowCampaignId",
                        column: x => x.WorkflowCampaignId,
                        principalSchema: "marketing",
                        principalTable: "WorkflowCampaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StepTransitions",
                schema: "marketing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Condition = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    WorkflowCampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StepTransitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StepTransitions_WorkflowCampaigns_WorkflowCampaignId",
                        column: x => x.WorkflowCampaignId,
                        principalSchema: "marketing",
                        principalTable: "WorkflowCampaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignEnrollments_TenantId",
                schema: "marketing",
                table: "CampaignEnrollments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignEnrollments_TenantId_WorkflowCampaignId",
                schema: "marketing",
                table: "CampaignEnrollments",
                columns: new[] { "TenantId", "WorkflowCampaignId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignResponses_TenantId",
                schema: "marketing",
                table: "CampaignResponses",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignResponses_TenantId_CampaignId",
                schema: "marketing",
                table: "CampaignResponses",
                columns: new[] { "TenantId", "CampaignId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSegments_TenantId",
                schema: "marketing",
                table: "CampaignSegments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSegments_TenantId_BusinessUnitId",
                schema: "marketing",
                table: "CampaignSegments",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSteps_WorkflowCampaignId",
                schema: "marketing",
                table: "CampaignSteps",
                column: "WorkflowCampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_SingleSendCampaigns_TenantId",
                schema: "marketing",
                table: "SingleSendCampaigns",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SingleSendCampaigns_TenantId_BusinessUnitId",
                schema: "marketing",
                table: "SingleSendCampaigns",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_StepTransitions_WorkflowCampaignId",
                schema: "marketing",
                table: "StepTransitions",
                column: "WorkflowCampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowCampaigns_TenantId",
                schema: "marketing",
                table: "WorkflowCampaigns",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowCampaigns_TenantId_BusinessUnitId",
                schema: "marketing",
                table: "WorkflowCampaigns",
                columns: new[] { "TenantId", "BusinessUnitId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignEnrollments",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "CampaignResponses",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "CampaignSegments",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "CampaignSteps",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "SingleSendCampaigns",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "StepTransitions",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "WorkflowCampaigns",
                schema: "marketing");
        }
    }
}
