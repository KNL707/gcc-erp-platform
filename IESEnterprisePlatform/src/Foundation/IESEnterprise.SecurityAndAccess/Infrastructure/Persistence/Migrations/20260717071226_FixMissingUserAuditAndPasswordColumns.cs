using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FixMissingUserAuditAndPasswordColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'DeactivatedAt') IS NULL
            ALTER TABLE [security].[Users] ADD [DeactivatedAt] datetimeoffset NULL;
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'DeactivatedBy') IS NULL
            ALTER TABLE [security].[Users] ADD [DeactivatedBy] uniqueidentifier NULL;
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'LastLoginAt') IS NULL
            ALTER TABLE [security].[Users] ADD [LastLoginAt] datetimeoffset NULL;
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'LastModifiedAt') IS NULL
            ALTER TABLE [security].[Users] ADD [LastModifiedAt] datetimeoffset NULL;
        """);

            // NOT NULL columns — DEFAULT lets this apply cleanly to a table with
            // existing rows (backfills them with a placeholder; affected users need
            // a password reset) AND to a brand-new empty table (default is irrelevant
            // there since there are no existing rows to backfill).
            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'PasswordHash') IS NULL
            ALTER TABLE [security].[Users]
                ADD [PasswordHash] nvarchar(512) NOT NULL
                    CONSTRAINT DF_Users_PasswordHash_Temp DEFAULT (N'');
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'PasswordHashAlgorithm') IS NULL
            ALTER TABLE [security].[Users]
                ADD [PasswordHashAlgorithm] nvarchar(50) NOT NULL
                    CONSTRAINT DF_Users_PasswordHashAlgorithm_Temp DEFAULT (N'Sha256');
        """);
        }

        /// <inheritdoc />

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'PasswordHashAlgorithm') IS NOT NULL
            ALTER TABLE [security].[Users] DROP COLUMN [PasswordHashAlgorithm];
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'PasswordHash') IS NOT NULL
            ALTER TABLE [security].[Users] DROP COLUMN [PasswordHash];
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'LastModifiedAt') IS NOT NULL
            ALTER TABLE [security].[Users] DROP COLUMN [LastModifiedAt];
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'LastLoginAt') IS NOT NULL
            ALTER TABLE [security].[Users] DROP COLUMN [LastLoginAt];
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'DeactivatedBy') IS NOT NULL
            ALTER TABLE [security].[Users] DROP COLUMN [DeactivatedBy];
        """);

            migrationBuilder.Sql("""
        IF COL_LENGTH('security.Users', 'DeactivatedAt') IS NOT NULL
            ALTER TABLE [security].[Users] DROP COLUMN [DeactivatedAt];
        """);
        }
    }
}
