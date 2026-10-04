using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// FC-4 — add ExchangeRates + TenantReportingCurrencies to sales.TenantAccessPolicy.
    /// </summary>
    public partial class AddRlsExchangeRatesAndReportingCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantAccessPolicy' AND SCHEMA_NAME(schema_id) = N'sales')
BEGIN
    IF EXISTS (SELECT 1 FROM sys.tables t INNER JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE t.name = N'ExchangeRates' AND s.name = N'sales')
    BEGIN
        ALTER SECURITY POLICY sales.TenantAccessPolicy
        ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.ExchangeRates,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.ExchangeRates AFTER INSERT,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.ExchangeRates AFTER UPDATE;
    END

    IF EXISTS (SELECT 1 FROM sys.tables t INNER JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE t.name = N'TenantReportingCurrencies' AND s.name = N'sales')
    BEGIN
        ALTER SECURITY POLICY sales.TenantAccessPolicy
        ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.TenantReportingCurrencies,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.TenantReportingCurrencies AFTER INSERT,
        ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.TenantReportingCurrencies AFTER UPDATE;
    END
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantAccessPolicy' AND SCHEMA_NAME(schema_id) = N'sales')
BEGIN
    BEGIN TRY
        ALTER SECURITY POLICY sales.TenantAccessPolicy
        DROP FILTER PREDICATE ON sales.ExchangeRates,
        DROP BLOCK PREDICATE ON sales.ExchangeRates AFTER INSERT,
        DROP BLOCK PREDICATE ON sales.ExchangeRates AFTER UPDATE;
    END TRY BEGIN CATCH END CATCH

    BEGIN TRY
        ALTER SECURITY POLICY sales.TenantAccessPolicy
        DROP FILTER PREDICATE ON sales.TenantReportingCurrencies,
        DROP BLOCK PREDICATE ON sales.TenantReportingCurrencies AFTER INSERT,
        DROP BLOCK PREDICATE ON sales.TenantReportingCurrencies AFTER UPDATE;
    END TRY BEGIN CATCH END CATCH
END
");
        }
    }
}
