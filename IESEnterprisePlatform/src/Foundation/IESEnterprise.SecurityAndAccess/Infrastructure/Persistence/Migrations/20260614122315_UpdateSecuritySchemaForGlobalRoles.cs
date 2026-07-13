using Microsoft.EntityFrameworkCore.Migrations;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Migrations;

public partial class UpdateSecuritySchemaForGlobalRoles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // ========================================================================
        // STEP 1: Drop FOREIGN KEY CONSTRAINTS first
        // ========================================================================

        migrationBuilder.Sql(@"
            IF EXISTS (SELECT name FROM sys.foreign_keys 
                       WHERE name = N'FK_UserRoleAssignments_DataAccessPolicies' 
                       AND parent_object_id = OBJECT_ID(N'[security].[UserRoleAssignments]'))
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] DROP CONSTRAINT [FK_UserRoleAssignments_DataAccessPolicies];
            END");

        // ========================================================================
        // STEP 2: Drop UNIQUE CONSTRAINTS and INDEXES
        // ========================================================================

        migrationBuilder.Sql(@"
            IF EXISTS (SELECT name FROM sys.key_constraints 
                       WHERE name = N'UX_UserDataAccessPolicies_User_Policy_BU' 
                       AND parent_object_id = OBJECT_ID(N'[security].[UserDataAccessPolicies]'))
            BEGIN
                ALTER TABLE [security].[UserDataAccessPolicies] DROP CONSTRAINT [UX_UserDataAccessPolicies_User_Policy_BU];
            END");

        migrationBuilder.Sql(@"
            IF EXISTS (SELECT name FROM sys.key_constraints 
                       WHERE name = N'UX_UserRoleAssignments_User_Role_BU' 
                       AND parent_object_id = OBJECT_ID(N'[security].[UserRoleAssignments]'))
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] DROP CONSTRAINT [UX_UserRoleAssignments_User_Role_BU];
            END");

        migrationBuilder.Sql(@"
            IF EXISTS (SELECT name FROM sys.indexes 
                       WHERE name = N'IX_UserRoleAssignments_Role_BU' 
                       AND object_id = OBJECT_ID(N'[security].[UserRoleAssignments]'))
            BEGIN
                DROP INDEX [IX_UserRoleAssignments_Role_BU] ON [security].[UserRoleAssignments];
            END");

        // ========================================================================
        // STEP 3: Drop columns
        // ========================================================================

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserRoleAssignments]', 'BusinessUnitId') IS NOT NULL
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] DROP COLUMN [BusinessUnitId];
            END");

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserRoleAssignments]', 'DataAccessPolicyId') IS NOT NULL
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] DROP COLUMN [DataAccessPolicyId];
            END");

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserDataAccessPolicies]', 'BusinessUnitId') IS NOT NULL
            BEGIN
                ALTER TABLE [security].[UserDataAccessPolicies] DROP COLUMN [BusinessUnitId];
            END");

        // ========================================================================
        // STEP 4: Rename columns
        // ========================================================================

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserRoleAssignments]', 'RoleId') IS NOT NULL
            BEGIN
                EXEC sp_rename '[security].[UserRoleAssignments].[RoleId]', 'ApplicationRoleId', 'COLUMN';
            END");

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserDataAccessPolicies]', 'PolicyId') IS NOT NULL
            BEGIN
                EXEC sp_rename '[security].[UserDataAccessPolicies].[PolicyId]', 'DataAccessPolicyId', 'COLUMN';
            END");

        // ========================================================================
        // STEP 4.5 (ADDED — was missing from the original migration):
        // RevokedAt/RevokedBy soft-delete audit columns. STEP 5 below creates a
        // filtered unique index on RevokedAt, but nothing before this point ever
        // added the column. On IES_Enterprise_Model this went unnoticed because
        // the column already existed there (added manually pre-scaffold) — on any
        // genuinely fresh database (e.g. a new Isolated-tier tenant) this failed
        // with "Invalid column name 'RevokedAt'". Guarded the same way as every
        // other step in this file, so this is a safe no-op wherever the columns
        // already exist. RevokedBy added alongside it per the same documented
        // pairing referenced elsewhere in the project handoff (Issue #45) — if
        // this type ever turns out to be wrong, it's isolated to these two lines.
        // ========================================================================

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserRoleAssignments]', 'RevokedAt') IS NULL
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] ADD [RevokedAt] datetimeoffset NULL;
            END");

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserRoleAssignments]', 'RevokedBy') IS NULL
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] ADD [RevokedBy] uniqueidentifier NULL;
            END");

        // ========================================================================
        // STEP 5: Create new indexes
        // ========================================================================

        migrationBuilder.CreateIndex(
            name: "IX_UserRoleAssignments_UserId_ApplicationRoleId",
            schema: "security",
            table: "UserRoleAssignments",
            columns: new[] { "UserId", "ApplicationRoleId" },
            unique: true,
            filter: "[RevokedAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserDataAccessPolicies_UserId_DataAccessPolicyId",
            schema: "security",
            table: "UserDataAccessPolicies",
            columns: new[] { "UserId", "DataAccessPolicyId" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Drop new indexes
        migrationBuilder.DropIndex(
            name: "IX_UserRoleAssignments_UserId_ApplicationRoleId",
            schema: "security",
            table: "UserRoleAssignments");

        migrationBuilder.DropIndex(
            name: "IX_UserDataAccessPolicies_UserId_DataAccessPolicyId",
            schema: "security",
            table: "UserDataAccessPolicies");

        // Drop the audit columns added in STEP 4.5 of Up()
        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserRoleAssignments]', 'RevokedAt') IS NOT NULL
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] DROP COLUMN [RevokedAt];
            END");

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserRoleAssignments]', 'RevokedBy') IS NOT NULL
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] DROP COLUMN [RevokedBy];
            END");

        // Rename columns back
        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserRoleAssignments]', 'ApplicationRoleId') IS NOT NULL
            BEGIN
                EXEC sp_rename '[security].[UserRoleAssignments].[ApplicationRoleId]', 'RoleId', 'COLUMN';
            END");

        migrationBuilder.Sql(@"
            IF COL_LENGTH('[security].[UserDataAccessPolicies]', 'DataAccessPolicyId') IS NOT NULL
            BEGIN
                EXEC sp_rename '[security].[UserDataAccessPolicies].[DataAccessPolicyId]', 'PolicyId', 'COLUMN';
            END");

        // Add columns back
        migrationBuilder.AddColumn<Guid>(
            name: "BusinessUnitId",
            schema: "security",
            table: "UserRoleAssignments",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: Guid.Empty);

        migrationBuilder.AddColumn<Guid>(
            name: "DataAccessPolicyId",
            schema: "security",
            table: "UserRoleAssignments",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "BusinessUnitId",
            schema: "security",
            table: "UserDataAccessPolicies",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: Guid.Empty);

        // Recreate constraints and indexes
        migrationBuilder.CreateIndex(
            name: "UX_UserRoleAssignments_User_Role_BU",
            schema: "security",
            table: "UserRoleAssignments",
            columns: new[] { "UserId", "RoleId", "BusinessUnitId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_UserDataAccessPolicies_User_Policy_BU",
            schema: "security",
            table: "UserDataAccessPolicies",
            columns: new[] { "UserId", "PolicyId", "BusinessUnitId" },
            unique: true);

        // Recreate FK constraint
        migrationBuilder.Sql(@"
            IF NOT EXISTS (SELECT name FROM sys.foreign_keys 
                           WHERE name = N'FK_UserRoleAssignments_DataAccessPolicies' 
                           AND parent_object_id = OBJECT_ID(N'[security].[UserRoleAssignments]'))
            BEGIN
                ALTER TABLE [security].[UserRoleAssignments] 
                ADD CONSTRAINT [FK_UserRoleAssignments_DataAccessPolicies] 
                FOREIGN KEY ([DataAccessPolicyId]) 
                REFERENCES [security].[DataAccessPolicies]([PolicyId]);
            END");
    }
}