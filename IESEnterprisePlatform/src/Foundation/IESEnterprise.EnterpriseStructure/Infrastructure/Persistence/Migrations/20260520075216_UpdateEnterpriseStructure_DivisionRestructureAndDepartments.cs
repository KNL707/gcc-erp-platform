using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateEnterpriseStructure_DivisionRestructureAndDepartments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LegalReportingUnits_LegalEntities_LegalEntityId",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LegalReportingUnits",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropIndex(
                name: "UX_Enterprises_TenantId",
                schema: "enterprise",
                table: "Enterprises");

            migrationBuilder.DropIndex(
                name: "IX_Divisions_TenantId",
                schema: "enterprise",
                table: "Divisions");

            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_LegalEntity",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_Tenant_Active",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.DropColumn(
                name: "AddressLine1",
                schema: "enterprise",
                table: "LegalEntities");

            migrationBuilder.DropColumn(
                name: "AddressLine2",
                schema: "enterprise",
                table: "LegalEntities");

            migrationBuilder.DropColumn(
                name: "City",
                schema: "enterprise",
                table: "LegalEntities");

            migrationBuilder.DropColumn(
                name: "Country",
                schema: "enterprise",
                table: "LegalEntities");

            migrationBuilder.DropColumn(
                name: "IdentifyingJurisdiction",
                schema: "enterprise",
                table: "LegalEntities");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                schema: "enterprise",
                table: "LegalEntities");

            migrationBuilder.DropColumn(
                name: "TaxJurisdiction",
                schema: "enterprise",
                table: "LegalEntities");

            migrationBuilder.DropColumn(
                name: "TaxRegistrationNumber",
                schema: "enterprise",
                table: "LegalEntities");

            migrationBuilder.DropColumn(
                name: "EnabledFunctions",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.DropColumn(
                name: "PrimaryLedgerId",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.RenameColumn(
                name: "ReportingUnitId",
                schema: "enterprise",
                table: "LegalReportingUnits",
                newName: "LegalReportingUnitId");

            migrationBuilder.RenameColumn(
                name: "IsPrimary",
                schema: "enterprise",
                table: "LegalReportingUnits",
                newName: "IsActive");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "enterprise",
                table: "LegalReportingUnits",
                newName: "RegisteredAt");

            migrationBuilder.RenameIndex(
                name: "IX_LegalEntities_Tenant_Enterprise",
                schema: "enterprise",
                table: "LegalEntities",
                newName: "IX_LegalEntities_TenantId_EnterpriseId");

            migrationBuilder.RenameColumn(
                name: "DefaultLegalEntityId",
                schema: "enterprise",
                table: "BusinessUnits",
                newName: "LegalReportingUnitId");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AddColumn<string>(
                name: "AddressLine1",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "AddressLine2",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IdentifyingJurisdiction",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaxJurisdiction",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TaxRegistrationNumber",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "Enterprises",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "enterprise",
                table: "Enterprises",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "Divisions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "enterprise",
                table: "Divisions",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Depth",
                schema: "enterprise",
                table: "Divisions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "EnterpriseId",
                schema: "enterprise",
                table: "Divisions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "enterprise",
                table: "Divisions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<Guid>(
                name: "DivisionId",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_LegalReportingUnits",
                schema: "enterprise",
                table: "LegalReportingUnits",
                column: "LegalReportingUnitId");

            migrationBuilder.CreateTable(
                name: "Departments",
                schema: "enterprise",
                columns: table => new
                {
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnterpriseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ScopeType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CostCenterCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Departments", x => x.DepartmentId);
                });

            migrationBuilder.CreateTable(
                name: "DepartmentAssignments",
                schema: "enterprise",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedBusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepartmentAssignments", x => x.AssignmentId);
                    table.ForeignKey(
                        name: "FK_DepartmentAssignments_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalSchema: "enterprise",
                        principalTable: "Departments",
                        principalColumn: "DepartmentId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LegalReportingUnits_TenantId_LegalEntityId",
                schema: "enterprise",
                table: "LegalReportingUnits",
                columns: new[] { "TenantId", "LegalEntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_LegalReportingUnits_TenantId_TRN",
                schema: "enterprise",
                table: "LegalReportingUnits",
                columns: new[] { "TenantId", "TaxRegistrationNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enterprises_TenantId",
                schema: "enterprise",
                table: "Enterprises",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Divisions_ParentDivisionId",
                schema: "enterprise",
                table: "Divisions",
                column: "ParentDivisionId");

            migrationBuilder.CreateIndex(
                name: "IX_Divisions_TenantId_EnterpriseId",
                schema: "enterprise",
                table: "Divisions",
                columns: new[] { "TenantId", "EnterpriseId" });

            migrationBuilder.CreateIndex(
                name: "IX_Divisions_TenantId_ParentDivisionId",
                schema: "enterprise",
                table: "Divisions",
                columns: new[] { "TenantId", "ParentDivisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_DivisionId",
                schema: "enterprise",
                table: "BusinessUnits",
                column: "DivisionId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_TenantId_DivisionId",
                schema: "enterprise",
                table: "BusinessUnits",
                columns: new[] { "TenantId", "DivisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_TenantId_LegalReportingUnitId",
                schema: "enterprise",
                table: "BusinessUnits",
                columns: new[] { "TenantId", "LegalReportingUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentAssignments_DepartmentId",
                schema: "enterprise",
                table: "DepartmentAssignments",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentAssignments_TenantId_BusinessUnitId",
                schema: "enterprise",
                table: "DepartmentAssignments",
                columns: new[] { "TenantId", "AssignedBusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentAssignments_TenantId_DepartmentId",
                schema: "enterprise",
                table: "DepartmentAssignments",
                columns: new[] { "TenantId", "DepartmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_Departments_TenantId_Code",
                schema: "enterprise",
                table: "Departments",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Departments_TenantId_EnterpriseId",
                schema: "enterprise",
                table: "Departments",
                columns: new[] { "TenantId", "EnterpriseId" });

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessUnits_Divisions_DivisionId",
                schema: "enterprise",
                table: "BusinessUnits",
                column: "DivisionId",
                principalSchema: "enterprise",
                principalTable: "Divisions",
                principalColumn: "DivisionId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Divisions_Divisions_ParentDivisionId",
                schema: "enterprise",
                table: "Divisions",
                column: "ParentDivisionId",
                principalSchema: "enterprise",
                principalTable: "Divisions",
                principalColumn: "DivisionId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BusinessUnits_Divisions_DivisionId",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.DropForeignKey(
                name: "FK_Divisions_Divisions_ParentDivisionId",
                schema: "enterprise",
                table: "Divisions");

            migrationBuilder.DropTable(
                name: "DepartmentAssignments",
                schema: "enterprise");

            migrationBuilder.DropTable(
                name: "Departments",
                schema: "enterprise");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LegalReportingUnits",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropIndex(
                name: "IX_LegalReportingUnits_TenantId_LegalEntityId",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropIndex(
                name: "IX_LegalReportingUnits_TenantId_TRN",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropIndex(
                name: "IX_Enterprises_TenantId",
                schema: "enterprise",
                table: "Enterprises");

            migrationBuilder.DropIndex(
                name: "IX_Divisions_ParentDivisionId",
                schema: "enterprise",
                table: "Divisions");

            migrationBuilder.DropIndex(
                name: "IX_Divisions_TenantId_EnterpriseId",
                schema: "enterprise",
                table: "Divisions");

            migrationBuilder.DropIndex(
                name: "IX_Divisions_TenantId_ParentDivisionId",
                schema: "enterprise",
                table: "Divisions");

            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_DivisionId",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_TenantId_DivisionId",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_TenantId_LegalReportingUnitId",
                schema: "enterprise",
                table: "BusinessUnits");

            migrationBuilder.DropColumn(
                name: "AddressLine1",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "AddressLine2",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "City",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "Country",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "IdentifyingJurisdiction",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "TaxJurisdiction",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "TaxRegistrationNumber",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "enterprise",
                table: "LegalReportingUnits");

            migrationBuilder.DropColumn(
                name: "Depth",
                schema: "enterprise",
                table: "Divisions");

            migrationBuilder.DropColumn(
                name: "EnterpriseId",
                schema: "enterprise",
                table: "Divisions");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "enterprise",
                table: "Divisions");

            migrationBuilder.RenameColumn(
                name: "LegalReportingUnitId",
                schema: "enterprise",
                table: "LegalReportingUnits",
                newName: "ReportingUnitId");

            migrationBuilder.RenameColumn(
                name: "RegisteredAt",
                schema: "enterprise",
                table: "LegalReportingUnits",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "IsActive",
                schema: "enterprise",
                table: "LegalReportingUnits",
                newName: "IsPrimary");

            migrationBuilder.RenameIndex(
                name: "IX_LegalEntities_TenantId_EnterpriseId",
                schema: "enterprise",
                table: "LegalEntities",
                newName: "IX_LegalEntities_Tenant_Enterprise");

            migrationBuilder.RenameColumn(
                name: "LegalReportingUnitId",
                schema: "enterprise",
                table: "BusinessUnits",
                newName: "DefaultLegalEntityId");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "LegalReportingUnits",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.AddColumn<string>(
                name: "AddressLine1",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "AddressLine2",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IdentifyingJurisdiction",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaxJurisdiction",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TaxRegistrationNumber",
                schema: "enterprise",
                table: "LegalEntities",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "Enterprises",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "enterprise",
                table: "Enterprises",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "Divisions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "enterprise",
                table: "Divisions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.AlterColumn<Guid>(
                name: "DivisionId",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EnabledFunctions",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PrimaryLedgerId",
                schema: "enterprise",
                table: "BusinessUnits",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_LegalReportingUnits",
                schema: "enterprise",
                table: "LegalReportingUnits",
                columns: new[] { "LegalEntityId", "ReportingUnitId" });

            migrationBuilder.CreateIndex(
                name: "UX_Enterprises_TenantId",
                schema: "enterprise",
                table: "Enterprises",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Divisions_TenantId",
                schema: "enterprise",
                table: "Divisions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_LegalEntity",
                schema: "enterprise",
                table: "BusinessUnits",
                column: "DefaultLegalEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_Tenant_Active",
                schema: "enterprise",
                table: "BusinessUnits",
                columns: new[] { "TenantId", "IsActive" });

            migrationBuilder.AddForeignKey(
                name: "FK_LegalReportingUnits_LegalEntities_LegalEntityId",
                schema: "enterprise",
                table: "LegalReportingUnits",
                column: "LegalEntityId",
                principalSchema: "enterprise",
                principalTable: "LegalEntities",
                principalColumn: "LegalEntityId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
