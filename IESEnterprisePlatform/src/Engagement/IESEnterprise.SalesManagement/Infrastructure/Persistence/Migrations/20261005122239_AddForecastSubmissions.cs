using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddForecastSubmissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ForecastLines",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ManagerCategoryOverride = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    OverriddenByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OverrideReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StageAtSubmit = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ProbabilityAtSubmit = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    ValueAtSubmit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrencyAtSubmit = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    ReportingAmountAtSubmit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    FxRateUsed = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: true),
                    FxRateDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TerritoryIdAtSubmit = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerUserIdAtSubmit = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExpectedCloseDateAtSubmit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsSnapshot = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastLines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ForecastPeriods",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Start = table.Column<DateOnly>(type: "date", nullable: false),
                    End = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastPeriods", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ForecastSubmissions",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    NoCloseDateCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastSubmissions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ForecastLines_SubmissionId_OpportunityId",
                schema: "sales",
                table: "ForecastLines",
                columns: new[] { "SubmissionId", "OpportunityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastLines_TenantId",
                schema: "sales",
                table: "ForecastLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ForecastLines_TenantId_SubmissionId",
                schema: "sales",
                table: "ForecastLines",
                columns: new[] { "TenantId", "SubmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ForecastPeriods_TenantId",
                schema: "sales",
                table: "ForecastPeriods",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ForecastPeriods_TenantId_PeriodType_Start",
                schema: "sales",
                table: "ForecastPeriods",
                columns: new[] { "TenantId", "PeriodType", "Start" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastSubmissions_TenantId",
                schema: "sales",
                table: "ForecastSubmissions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ForecastSubmissions_TenantId_BusinessUnitId_PeriodId_SubmittedByUserId",
                schema: "sales",
                table: "ForecastSubmissions",
                columns: new[] { "TenantId", "BusinessUnitId", "PeriodId", "SubmittedByUserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ForecastLines",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "ForecastPeriods",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "ForecastSubmissions",
                schema: "sales");
        }
    }
}
