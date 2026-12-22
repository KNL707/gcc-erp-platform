using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations;

/// <summary>
/// CM-8 CommunicationConsents + CM-9 CustomFieldDefinitions/Values.
/// Prefer regenerating with ef migrations add if design-time works; this is a fallback Up().
/// </summary>
public partial class AddConsentAndCustomFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CommunicationConsents",
            schema: "crm",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubjectType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Channel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                LegalBasis = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                ChannelAddressNormalized = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                CapturedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CapturedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_CommunicationConsents", x => x.Id));

        migrationBuilder.CreateIndex(
            name: "IX_CommunicationConsents_TenantId",
            schema: "crm",
            table: "CommunicationConsents",
            column: "TenantId");
        migrationBuilder.CreateIndex(
            name: "IX_CommunicationConsents_TenantId_SubjectType_SubjectId",
            schema: "crm",
            table: "CommunicationConsents",
            columns: new[] { "TenantId", "SubjectType", "SubjectId" });
        migrationBuilder.CreateIndex(
            name: "IX_CommunicationConsents_ChannelAddress",
            schema: "crm",
            table: "CommunicationConsents",
            columns: new[] { "TenantId", "Channel", "ChannelAddressNormalized" });

        migrationBuilder.CreateTable(
            name: "CustomFieldDefinitions",
            schema: "crm",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                FieldKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                DataType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                IsRequired = table.Column<bool>(type: "bit", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                OptionsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_CustomFieldDefinitions", x => x.Id));

        migrationBuilder.CreateIndex(
            name: "IX_CustomFieldDefinitions_Tenant_Entity_Key",
            schema: "crm",
            table: "CustomFieldDefinitions",
            columns: new[] { "TenantId", "EntityType", "FieldKey" },
            unique: true);

        migrationBuilder.CreateTable(
            name: "CustomFieldValues",
            schema: "crm",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FieldKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                ValueJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_CustomFieldValues", x => x.Id));

        migrationBuilder.CreateIndex(
            name: "IX_CustomFieldValues_Entity_Key",
            schema: "crm",
            table: "CustomFieldValues",
            columns: new[] { "TenantId", "EntityType", "EntityId", "FieldKey" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_CustomFieldValues_TenantId_EntityType_EntityId",
            schema: "crm",
            table: "CustomFieldValues",
            columns: new[] { "TenantId", "EntityType", "EntityId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "CommunicationConsents", schema: "crm");
        migrationBuilder.DropTable(name: "CustomFieldDefinitions", schema: "crm");
        migrationBuilder.DropTable(name: "CustomFieldValues", schema: "crm");
    }
}
