using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserNameDenormalization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChangedByUserName",
                schema: "crm",
                table: "OpportunityStageHistories",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UploadedByUserName",
                schema: "crm",
                table: "OpportunityStageAttachments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignedToUserName",
                schema: "crm",
                table: "Opportunities",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChangedByUserName",
                schema: "crm",
                table: "OpportunityStageHistories");

            migrationBuilder.DropColumn(
                name: "UploadedByUserName",
                schema: "crm",
                table: "OpportunityStageAttachments");

            migrationBuilder.DropColumn(
                name: "AssignedToUserName",
                schema: "crm",
                table: "Opportunities");
        }
    }
}
