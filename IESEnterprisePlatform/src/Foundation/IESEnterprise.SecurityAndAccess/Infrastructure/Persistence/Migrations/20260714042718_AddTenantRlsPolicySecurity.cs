using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantRlsPolicySecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ================================================================
            // STEP 1: UserRoleAssignments.TenantId — add/backfill/lock down.
            // Neither InitialSecuritySchema nor UpdateSecuritySchemaForGlobalRoles
            // ever created this column, despite SecurityConfigurations.cs mapping
            // it as required. Same class of gap as RevokedAt/RevokedBy earlier.
            // Guarded so this is a real fix on IES_Enterprise_Model (has actual
            // rows to backfill via the UserId -> Users.TenantId join) and a safe
            // no-op-with-real-effect on any fresh database (zero rows, backfill
            // does nothing, NOT NULL lock succeeds trivially).
            // ================================================================
            migrationBuilder.Sql(@"
                IF COL_LENGTH('[security].[UserRoleAssignments]', 'TenantId') IS NULL
                BEGIN
                    ALTER TABLE [security].[UserRoleAssignments] ADD [TenantId] uniqueidentifier NULL;
                END");

            migrationBuilder.Sql(@"
                UPDATE ura
                SET ura.TenantId = u.TenantId
                FROM security.UserRoleAssignments ura
                JOIN security.Users u ON ura.UserId = u.UserId
                WHERE ura.TenantId IS NULL;");

            // Deliberately unguarded — if any row still has a NULL TenantId after
            // the backfill (e.g. an orphaned UserId with no matching User row),
            // this should fail loudly with a clear constraint violation rather
            // than silently leave a nullable column masquerading as required.
            migrationBuilder.Sql(
                "ALTER TABLE [security].[UserRoleAssignments] ALTER COLUMN [TenantId] uniqueidentifier NOT NULL;");

            // ================================================================
            // STEP 2: Predicate functions. Two variants:
            //   - fn_TenantAccessPredicate: standard, strict equality.
            //   - fn_TenantAccessPredicateNullable: also allows TenantId IS NULL
            //     through, for ApplicationRoles specifically — its TenantId column
            //     is nullable by design (paired with IsSystemRole), suggesting
            //     tenant-global system roles are an intentional feature, not an
            //     oversight. A strict predicate here would hide every system role
            //     from every tenant except db_owner. Safe either way: if it turns
            //     out no ApplicationRoles row actually has a NULL TenantId today,
            //     this variant behaves identically to the strict one.
            // ================================================================
            migrationBuilder.Sql(@"
                CREATE FUNCTION security.fn_TenantAccessPredicate(@TenantId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier)
                      OR IS_MEMBER('db_owner') = 1;");

            migrationBuilder.Sql(@"
                CREATE FUNCTION security.fn_TenantAccessPredicateNullable(@TenantId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS RETURN SELECT 1 AS fn_result
                   WHERE @TenantId IS NULL
                      OR @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier)
                      OR IS_MEMBER('db_owner') = 1;");

            // ================================================================
            // STEP 3: Security policy across all 6 tenant-scoped Security tables.
            // ================================================================
            migrationBuilder.Sql(@"
                CREATE SECURITY POLICY security.TenantAccessPolicy
                ADD FILTER PREDICATE security.fn_TenantAccessPredicateNullable(TenantId) ON security.ApplicationRoles,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicateNullable(TenantId) ON security.ApplicationRoles AFTER INSERT,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicateNullable(TenantId) ON security.ApplicationRoles AFTER UPDATE,
                ADD FILTER PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.DataAccessPolicies,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.DataAccessPolicies AFTER INSERT,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.DataAccessPolicies AFTER UPDATE,
                ADD FILTER PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserDataAccessPolicies,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserDataAccessPolicies AFTER INSERT,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserDataAccessPolicies AFTER UPDATE,
                ADD FILTER PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserPreferences,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserPreferences AFTER INSERT,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserPreferences AFTER UPDATE,
                ADD FILTER PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.Users,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.Users AFTER INSERT,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.Users AFTER UPDATE,
                ADD FILTER PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserRoleAssignments,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserRoleAssignments AFTER INSERT,
                ADD BLOCK PREDICATE security.fn_TenantAccessPredicate(TenantId) ON security.UserRoleAssignments AFTER UPDATE
                WITH (STATE = ON);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS security.TenantAccessPolicy;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS security.fn_TenantAccessPredicate;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS security.fn_TenantAccessPredicateNullable;");
            // Deliberately NOT reverting the UserRoleAssignments.TenantId column —
            // rolling back a real, backfilled, now-populated column is destructive
            // and not something Down() should do silently.
        }
    }
}