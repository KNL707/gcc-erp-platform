using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRequesterBearerTokenToAiWorkflowRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RequesterBearerToken",
                schema: "aiorch",
                table: "AiWorkflowRuns",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequesterBearerToken",
                schema: "aiorch",
                table: "AiWorkflowRuns");
        }
    }
}
