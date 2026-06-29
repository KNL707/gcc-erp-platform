using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLeadContactFieldsAndOpportunityValue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignedToUserId",
                schema: "crm",
                table: "Opportunities",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                schema: "crm",
                table: "Opportunities",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EstimatedValue",
                schema: "crm",
                table: "Opportunities",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExpectedCloseDate",
                schema: "crm",
                table: "Opportunities",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Company",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EstimatedBudget",
                schema: "crm",
                table: "Leads",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JobTitle",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                schema: "crm",
                table: "Leads",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssignedToUserId",
                schema: "crm",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "Currency",
                schema: "crm",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "EstimatedValue",
                schema: "crm",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "ExpectedCloseDate",
                schema: "crm",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "City",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "Company",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "Country",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "Email",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "EstimatedBudget",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "FirstName",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "JobTitle",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "LastName",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "Phone",
                schema: "crm",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "Priority",
                schema: "crm",
                table: "Leads");
        }
    }
}
