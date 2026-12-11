using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.AuditLog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditEntryProvenanceColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AiCorrelationId",
                schema: "audit",
                table: "AuditEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByUserId",
                schema: "audit",
                table: "AuditEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangeOrigin",
                schema: "audit",
                table: "AuditEntries",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Feature",
                schema: "audit",
                table: "AuditEntries",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentCorrelationId",
                schema: "audit",
                table: "AuditEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Path",
                schema: "audit",
                table: "AuditEntries",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RequestedByUserId",
                schema: "audit",
                table: "AuditEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_Tenant_ActorUserId",
                schema: "audit",
                table: "AuditEntries",
                columns: new[] { "TenantId", "ActorUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_Tenant_AiCorrelationId",
                schema: "audit",
                table: "AuditEntries",
                columns: new[] { "TenantId", "AiCorrelationId" });

            migrationBuilder.CreateIndex(
                name: "UX_AuditEntries_Provenance",
                schema: "audit",
                table: "AuditEntries",
                columns: new[] { "TenantId", "AiCorrelationId", "EntityType", "EntityId", "Action" },
                unique: true,
                filter: "[AiCorrelationId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AuditEntries_Tenant_ActorUserId",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropIndex(
                name: "IX_AuditEntries_Tenant_AiCorrelationId",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropIndex(
                name: "UX_AuditEntries_Provenance",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "AiCorrelationId",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "ChangeOrigin",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "Feature",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "ParentCorrelationId",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "Path",
                schema: "audit",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "RequestedByUserId",
                schema: "audit",
                table: "AuditEntries");
        }
    }
}
