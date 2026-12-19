using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesCustomers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Customers",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LegalName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    TradingName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SourceCrmAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreditLimit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PaymentTerms = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TaxRegistrationNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    DefaultCurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CustomerAddresses",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddressType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Line1 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Line2 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Region = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PostalCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CountryCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerAddresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerAddresses_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "sales",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CustomerContacts",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerContacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerContacts_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "sales",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_TenantId",
                schema: "sales",
                table: "Customers",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_TenantId_BusinessUnitId",
                schema: "sales",
                table: "Customers",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_TenantId_CustomerNumber",
                schema: "sales",
                table: "Customers",
                columns: new[] { "TenantId", "CustomerNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Customers_TenantId_SourceCrmAccountId",
                schema: "sales",
                table: "Customers",
                columns: new[] { "TenantId", "SourceCrmAccountId" },
                unique: true,
                filter: "[SourceCrmAccountId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAddresses_CustomerId",
                schema: "sales",
                table: "CustomerAddresses",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerContacts_CustomerId",
                schema: "sales",
                table: "CustomerContacts",
                column: "CustomerId");

            // RLS — header TenantId + join-based children (same pattern as QuoteLines)
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'sales.fn_TenantAccessPredicate_ByCustomer', N'IF') IS NULL
BEGIN
    EXEC(N'
    CREATE FUNCTION sales.fn_TenantAccessPredicate_ByCustomer(@CustomerId uniqueidentifier)
    RETURNS TABLE WITH SCHEMABINDING
    AS RETURN SELECT 1 AS fn_result
       WHERE IS_MEMBER(''db_owner'') = 1
          OR EXISTS (SELECT 1 FROM sales.Customers c
                     WHERE c.Id = @CustomerId
                       AND c.TenantId = CAST(SESSION_CONTEXT(N''TenantId'') AS uniqueidentifier));
    ');
END
");

            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantAccessPolicy' AND schema_id = SCHEMA_ID(N'sales'))
BEGIN
    ALTER SECURITY POLICY sales.TenantAccessPolicy
        ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.Customers,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.Customers AFTER INSERT,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.Customers AFTER UPDATE,
        ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_ByCustomer(CustomerId) ON sales.CustomerContacts,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByCustomer(CustomerId) ON sales.CustomerContacts AFTER INSERT,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByCustomer(CustomerId) ON sales.CustomerContacts AFTER UPDATE,
        ADD FILTER PREDICATE sales.fn_TenantAccessPredicate_ByCustomer(CustomerId) ON sales.CustomerAddresses,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByCustomer(CustomerId) ON sales.CustomerAddresses AFTER INSERT,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate_ByCustomer(CustomerId) ON sales.CustomerAddresses AFTER UPDATE;
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantAccessPolicy' AND schema_id = SCHEMA_ID(N'sales'))
BEGIN
    BEGIN TRY
        ALTER SECURITY POLICY sales.TenantAccessPolicy
            DROP FILTER PREDICATE ON sales.CustomerAddresses,
            DROP BLOCK PREDICATE ON sales.CustomerAddresses AFTER INSERT,
            DROP BLOCK PREDICATE ON sales.CustomerAddresses AFTER UPDATE,
            DROP FILTER PREDICATE ON sales.CustomerContacts,
            DROP BLOCK PREDICATE ON sales.CustomerContacts AFTER INSERT,
            DROP BLOCK PREDICATE ON sales.CustomerContacts AFTER UPDATE,
            DROP FILTER PREDICATE ON sales.Customers,
            DROP BLOCK PREDICATE ON sales.Customers AFTER INSERT,
            DROP BLOCK PREDICATE ON sales.Customers AFTER UPDATE;
    END TRY BEGIN CATCH END CATCH
END
");

            migrationBuilder.DropTable(name: "CustomerAddresses", schema: "sales");
            migrationBuilder.DropTable(name: "CustomerContacts", schema: "sales");
            migrationBuilder.DropTable(name: "Customers", schema: "sales");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'sales.fn_TenantAccessPredicate_ByCustomer', N'IF') IS NOT NULL
    DROP FUNCTION sales.fn_TenantAccessPredicate_ByCustomer;
");
        }
    }
}
