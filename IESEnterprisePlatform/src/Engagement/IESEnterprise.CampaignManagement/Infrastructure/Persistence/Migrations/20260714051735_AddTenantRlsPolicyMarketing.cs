using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantRlsPolicyMarketing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Session 4 (RLS_Standard_Pool_Plan_Tenancy_v2.md) — marketing rollout.
            // Confirmed via sys.columns query: 7 tables carry TenantId directly.
            // CampaignSteps and StepTransitions are owned entities under
            // WorkflowCampaigns (OwnsMany) — no direct TenantId, scoped via
            // WorkflowCampaignId, same join-based pattern as sales's child tables.
            //
            // OutboxMessage and OutboxState are DELIBERATELY EXCLUDED — these are
            // MassTransit's own transactional outbox tables (its standard schema,
            // not part of this domain), have no TenantId column and no FK to any
            // domain table, and are shared message-delivery infrastructure that
            // MassTransit itself polls without tenant context. Applying a tenant
            // predicate here would be both technically impossible (no column to
            // reference) and conceptually wrong.

            // ── Standard predicate — direct TenantId tables ──────────────────────
            migrationBuilder.Sql(@"
                CREATE FUNCTION marketing.fn_TenantAccessPredicate(@TenantId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier)
                      OR IS_MEMBER('db_owner') = 1;");

            // ── Join-based predicate — owned entities scoped via WorkflowCampaignId ──
            migrationBuilder.Sql(@"
                CREATE FUNCTION marketing.fn_TenantAccessPredicate_ByWorkflowCampaign(@WorkflowCampaignId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE IS_MEMBER('db_owner') = 1
                      OR EXISTS (
                          SELECT 1 FROM marketing.WorkflowCampaigns wc
                          WHERE wc.Id = @WorkflowCampaignId
                            AND wc.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier));");

            // ── Security policy — 9 tenant-scoped tables (Outbox* excluded) ───────
            migrationBuilder.Sql(@"
                CREATE SECURITY POLICY marketing.TenantAccessPolicy
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignEnrollments,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignEnrollments AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignEnrollments AFTER UPDATE,
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignOutboxMessages,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignOutboxMessages AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignOutboxMessages AFTER UPDATE,
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignResponses,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignResponses AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignResponses AFTER UPDATE,
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignSegments,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignSegments AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.CampaignSegments AFTER UPDATE,
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.SdrNotifications,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.SdrNotifications AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.SdrNotifications AFTER UPDATE,
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.SingleSendCampaigns,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.SingleSendCampaigns AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.SingleSendCampaigns AFTER UPDATE,
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.WorkflowCampaigns,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.WorkflowCampaigns AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate(TenantId) ON marketing.WorkflowCampaigns AFTER UPDATE,
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate_ByWorkflowCampaign(WorkflowCampaignId) ON marketing.CampaignSteps,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate_ByWorkflowCampaign(WorkflowCampaignId) ON marketing.CampaignSteps AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate_ByWorkflowCampaign(WorkflowCampaignId) ON marketing.CampaignSteps AFTER UPDATE,
                ADD FILTER PREDICATE marketing.fn_TenantAccessPredicate_ByWorkflowCampaign(WorkflowCampaignId) ON marketing.StepTransitions,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate_ByWorkflowCampaign(WorkflowCampaignId) ON marketing.StepTransitions AFTER INSERT,
                ADD BLOCK PREDICATE marketing.fn_TenantAccessPredicate_ByWorkflowCampaign(WorkflowCampaignId) ON marketing.StepTransitions AFTER UPDATE
                WITH (STATE = ON);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS marketing.TenantAccessPolicy;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS marketing.fn_TenantAccessPredicate;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS marketing.fn_TenantAccessPredicate_ByWorkflowCampaign;");
        }
    }
}