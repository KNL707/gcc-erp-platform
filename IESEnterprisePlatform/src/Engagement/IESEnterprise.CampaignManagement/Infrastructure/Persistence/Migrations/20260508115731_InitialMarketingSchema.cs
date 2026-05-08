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
                    LastModifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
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
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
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
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SourceType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ExternalReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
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
                    Name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SegmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsAbTest = table.Column<bool>(type: "bit", nullable: false),
                    BudgetAmount = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    BudgetCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EmailTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VariantATemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VariantASplitRatio = table.Column<int>(type: "int", nullable: true),
                    VariantALabel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VariantBTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VariantBSplitRatio = table.Column<int>(type: "int", nullable: true),
                    VariantBLabel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WinningVariantTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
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
                    Name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SegmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BudgetAmount = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    BudgetCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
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
                    CampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EmailTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SmsTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TagName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DelayHours = table.Column<int>(type: "int", nullable: true),
                    Ordinal = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignSteps_WorkflowCampaigns_CampaignId",
                        column: x => x.CampaignId,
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
                    OwnerStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Condition = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StepTransitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StepTransitions_CampaignSteps_OwnerStepId",
                        column: x => x.OwnerStepId,
                        principalSchema: "marketing",
                        principalTable: "CampaignSteps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignEnrollments_TenantId_WorkflowCampaignId",
                schema: "marketing",
                table: "CampaignEnrollments",
                columns: new[] { "TenantId", "WorkflowCampaignId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignEnrollments_WorkflowCampaignId_ContactId_Status",
                schema: "marketing",
                table: "CampaignEnrollments",
                columns: new[] { "WorkflowCampaignId", "ContactId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignResponses_TenantId_CampaignId",
                schema: "marketing",
                table: "CampaignResponses",
                columns: new[] { "TenantId", "CampaignId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignResponses_TenantId_ContactId",
                schema: "marketing",
                table: "CampaignResponses",
                columns: new[] { "TenantId", "ContactId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSegments_TenantId_BusinessUnitId",
                schema: "marketing",
                table: "CampaignSegments",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSteps_CampaignId",
                schema: "marketing",
                table: "CampaignSteps",
                column: "CampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_SingleSendCampaigns_TenantId_BusinessUnitId",
                schema: "marketing",
                table: "SingleSendCampaigns",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_SingleSendCampaigns_TenantId_Status",
                schema: "marketing",
                table: "SingleSendCampaigns",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_StepTransitions_OwnerStepId_Condition",
                schema: "marketing",
                table: "StepTransitions",
                columns: new[] { "OwnerStepId", "Condition" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowCampaigns_TenantId_BusinessUnitId",
                schema: "marketing",
                table: "WorkflowCampaigns",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowCampaigns_TenantId_Status",
                schema: "marketing",
                table: "WorkflowCampaigns",
                columns: new[] { "TenantId", "Status" });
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
                name: "SingleSendCampaigns",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "StepTransitions",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "CampaignSteps",
                schema: "marketing");

            migrationBuilder.DropTable(
                name: "WorkflowCampaigns",
                schema: "marketing");
        }
    }
}
