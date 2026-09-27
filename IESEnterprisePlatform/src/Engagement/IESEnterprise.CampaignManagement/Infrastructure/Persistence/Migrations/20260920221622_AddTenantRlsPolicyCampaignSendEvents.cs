using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantRlsPolicyCampaignSendEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
            ALTER SECURITY POLICY marketing.TenantAccessPolicy
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignSendEvents,
                ADD BLOCK  PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignSendEvents AFTER INSERT,
                ADD BLOCK  PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignSendEvents AFTER UPDATE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
            ALTER SECURITY POLICY marketing.TenantAccessPolicy
                DROP FILTER PREDICATE ON marketing.CampaignSendEvents,
                DROP BLOCK  PREDICATE ON marketing.CampaignSendEvents AFTER INSERT,
                DROP BLOCK  PREDICATE ON marketing.CampaignSendEvents AFTER UPDATE;");
        }
    }
}
