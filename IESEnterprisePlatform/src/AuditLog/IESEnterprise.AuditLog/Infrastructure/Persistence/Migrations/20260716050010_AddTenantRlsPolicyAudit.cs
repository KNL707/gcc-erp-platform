using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.AuditLog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// Rule R-1 (v13 Known Issues): applies the same RLS pattern used for
    /// enterprise/ledger/security/crm/sales/marketing to the audit schema,
    /// which was only just registered in ContextRegistry/SqlMigrationRunner
    /// in Session 7 and never received RLS treatment.
    ///
    /// audit.AuditEntries carries a direct, required TenantId column
    /// (confirmed via AuditEntryConfiguration.cs — no HasColumnName override,
    /// column is literally "TenantId", already indexed) — this is the
    /// direct-predicate pattern, not the join-based pattern sales/marketing
    /// needed for their child tables.
    ///
    /// AuditEntry is an append-only aggregate (no domain Update() method),
    /// but the AFTER UPDATE block predicate is still included for defense-in-depth
    /// against a raw SQL UPDATE bypassing the domain layer entirely — consistent
    /// with how every other schema's policy was built regardless of the
    /// aggregate's own mutability, per the established Session 4 pattern.
    /// </summary>
    public partial class AddTenantRlsPolicyAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
            CREATE FUNCTION audit.fn_TenantAccessPredicate(@TenantId uniqueidentifier)
            RETURNS TABLE
            WITH SCHEMABINDING
            AS RETURN SELECT 1 AS fn_result
               WHERE @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier)
                  OR IS_MEMBER('db_owner') = 1;");

            migrationBuilder.Sql(@"
            CREATE SECURITY POLICY audit.TenantAccessPolicy
            ADD FILTER PREDICATE audit.fn_TenantAccessPredicate(TenantId) ON audit.AuditEntries,
            ADD BLOCK PREDICATE audit.fn_TenantAccessPredicate(TenantId) ON audit.AuditEntries AFTER INSERT,
            ADD BLOCK PREDICATE audit.fn_TenantAccessPredicate(TenantId) ON audit.AuditEntries AFTER UPDATE
            WITH (STATE = ON);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS audit.TenantAccessPolicy;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS audit.fn_TenantAccessPredicate;");
        }
    }
}