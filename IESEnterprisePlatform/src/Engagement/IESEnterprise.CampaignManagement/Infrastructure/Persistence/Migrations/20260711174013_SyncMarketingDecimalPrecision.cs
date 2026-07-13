using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SyncMarketingDecimalPrecision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            //migrationBuilder.DropColumn(
            //    name: "ContactEmail",
            //    schema: "marketing",
            //    table: "CampaignEnrollments");

            migrationBuilder.AlterColumn<decimal>(
                name: "VariantBSplitRatio",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "VariantASplitRatio",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "VariantBSplitRatio",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "VariantASplitRatio",
                schema: "marketing",
                table: "SingleSendCampaigns",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            //migrationBuilder.AddColumn<string>(
            //    name: "ContactEmail",
            //    schema: "marketing",
            //    table: "CampaignEnrollments",
            //    type: "nvarchar(max)",
            //    nullable: true);
        }
    }
}
