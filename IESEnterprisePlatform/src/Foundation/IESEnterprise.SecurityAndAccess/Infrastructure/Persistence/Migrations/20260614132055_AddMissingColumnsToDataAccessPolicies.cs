using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMissingColumnsToDataAccessPolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Add BusinessUnitId if it doesn't exist
            migrationBuilder.Sql(@"
        IF COL_LENGTH('[security].[DataAccessPolicies]', 'BusinessUnitId') IS NULL
        BEGIN
            ALTER TABLE [security].[DataAccessPolicies] ADD [BusinessUnitId] uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
        END");

            // Add ContextName if it doesn't exist
            migrationBuilder.Sql(@"
        IF COL_LENGTH('[security].[DataAccessPolicies]', 'ContextName') IS NULL
        BEGIN
            ALTER TABLE [security].[DataAccessPolicies] ADD [ContextName] nvarchar(100) NOT NULL DEFAULT '';
        END");

            // Add Description if it doesn't exist
            migrationBuilder.Sql(@"
        IF COL_LENGTH('[security].[DataAccessPolicies]', 'Description') IS NULL
        BEGIN
            ALTER TABLE [security].[DataAccessPolicies] ADD [Description] nvarchar(500) NULL;
        END");

            // Fix UserId column name in Users table (only if Id exists and UserId doesn't)
            migrationBuilder.Sql(@"
        IF COL_LENGTH('[security].[Users]', 'Id') IS NOT NULL 
           AND COL_LENGTH('[security].[Users]', 'UserId') IS NULL
        BEGIN
            EXEC sp_rename '[security].[Users].[Id]', 'UserId', 'COLUMN';
        END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "UserId",
                schema: "security",
                table: "Users",
                newName: "Id");
        }
    }
}
