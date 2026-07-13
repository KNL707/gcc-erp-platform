using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SyncSecurityModelSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // FIXED — this migration was scaffolded (presumably to sync the model
            // after UserDataAccessPolicy was added to the domain) but its body was
            // never filled in. Result: UserDataAccessPolicies has never been created
            // by any migration on any database — it only exists on IES_Enterprise_Model
            // because it was created manually outside the migration system at some
            // point. On any genuinely fresh database (e.g. a new Isolated-tier tenant),
            // this meant UpdateSecuritySchemaForGlobalRoles's later CreateIndex step
            // against this table failed outright: "Cannot find the object
            // security.UserDataAccessPolicies". Column shape matches
            // UserDataAccessPolicyConfiguration in SecurityConfigurations.cs exactly.
            //
            // Guarded with IF NOT EXISTS so this is a safe no-op on any database where
            // the table was already created manually (e.g. IES_Enterprise_Model) —
            // consistent with the defensive style already used elsewhere in this
            // migration history (see UpdateSecuritySchemaForGlobalRoles).
            migrationBuilder.Sql(@"
                IF OBJECT_ID(N'[security].[UserDataAccessPolicies]', 'U') IS NULL
                BEGIN
                    CREATE TABLE [security].[UserDataAccessPolicies]
                    (
                        [Id] int IDENTITY(1,1) NOT NULL,
                        [UserId] uniqueidentifier NOT NULL,
                        [DataAccessPolicyId] uniqueidentifier NOT NULL,
                        [TenantId] uniqueidentifier NOT NULL,
                        [AssignedAt] datetimeoffset NOT NULL,
                        CONSTRAINT [PK_UserDataAccessPolicies] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_UserDataAccessPolicies_Users_UserId] FOREIGN KEY ([UserId])
                            REFERENCES [security].[Users]([UserId]) ON DELETE CASCADE
                    );

                    CREATE INDEX [IX_UserDataAccessPolicies_TenantId]
                        ON [security].[UserDataAccessPolicies]([TenantId]);
                END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF OBJECT_ID(N'[security].[UserDataAccessPolicies]', 'U') IS NOT NULL
                BEGIN
                    DROP TABLE [security].[UserDataAccessPolicies];
                END");
        }
    }
}