using Microsoft.Data.SqlClient;
using Xunit;

namespace IESEnterprise.DataSecurity.Tests;

/// <summary>
/// Confirms every TenantId-bearing table in every Pool-eligible schema has a
/// live RLS security policy applying both a FILTER and a BLOCK predicate.
/// This is a database-state check, not a reflection check — deliberately kept
/// out of IESEnterprise.Architecture.Tests (NetArchTest cannot see SQL Server
/// objects at all; folding this in would corrupt that project's single
/// responsibility). Run this against a Pool-tier tenant database — e.g.
/// IES_Enterprise_IesStrategy — not the platform registry database.
///
/// Connection string comes from an environment variable, not appsettings, so
/// this can run in CI against a disposable test database without touching
/// any real tenant.
/// </summary>
public sealed class RowLevelSecurityTests
{
    private static string ConnectionString =>
        Environment.GetEnvironmentVariable("RLS_TEST_CONNECTION_STRING")
        ?? throw new InvalidOperationException(
            "RLS_TEST_CONNECTION_STRING environment variable is required for " +
            "IESEnterprise.DataSecurity.Tests. Point it at a Pool-tier tenant " +
            "database (e.g. IES_Enterprise_IesStrategy), never production.");

    /// <summary>
    /// Every table with a TenantId column, across every schema, must have an
    /// active security policy (STATE = ON) covering it.
    /// </summary>
    [Fact]
    public void Every_TenantId_table_has_an_active_security_policy()
    {
        var tenantIdTables = GetTenantIdBearingTables();
        var protectedTables = GetTablesCoveredByActivePolicy();

        var unprotected = tenantIdTables
            .Where(t => !protectedTables.Contains(t))
            .ToList();

        Assert.True(unprotected.Count == 0,
            "The following TenantId-bearing tables have NO active RLS security policy: " +
            string.Join(", ", unprotected) +
            ". Every table with a TenantId column in a Pool-eligible schema must be " +
            "covered by a FILTER + BLOCK predicate. See RLS Session 3/4 migrations " +
            "for the established pattern.");
    }

    /// <summary>
    /// Every protected table must have BOTH a FILTER predicate (blocks reads)
    /// AND a BLOCK predicate (blocks writes) — filter-only would leave writes
    /// with a mismatched TenantId unguarded, per Decision #3 of the RLS plan.
    /// </summary>
    [Fact]
    public void Every_protected_table_has_both_filter_and_block_predicates()
    {
        using var connection = new SqlConnection(ConnectionString);
        connection.Open();

        const string sql = @"
            SELECT
                sc.name AS SchemaName,
                t.name AS TableName,
                sp.predicate_type_desc AS PredicateType
            FROM sys.security_predicates sp
            JOIN sys.tables t ON sp.target_object_id = t.object_id
            JOIN sys.schemas sc ON t.schema_id = sc.schema_id
            JOIN sys.security_policies pol ON sp.object_id = pol.object_id
            WHERE pol.is_enabled = 1;";

        using var command = new SqlCommand(sql, connection);
        using var reader = command.ExecuteReader();

        var predicatesByTable = new Dictionary<string, HashSet<string>>();
        while (reader.Read())
        {
            var key = $"{reader["SchemaName"]}.{reader["TableName"]}";
            var predicateType = (string)reader["PredicateType"];

            if (!predicatesByTable.TryGetValue(key, out var set))
                predicatesByTable[key] = set = new HashSet<string>();

            set.Add(predicateType);
        }

        var incomplete = predicatesByTable
            .Where(kvp => !kvp.Value.Contains("FILTER") || !kvp.Value.Contains("BLOCK"))
            .Select(kvp => $"{kvp.Key} (has: {string.Join("/", kvp.Value)})")
            .ToList();

        Assert.True(incomplete.Count == 0,
            "The following tables have an incomplete RLS policy (missing FILTER or " +
            "BLOCK predicate): " + string.Join(", ", incomplete));
    }

    /// <summary>
    /// Regression guard: deliberately confirms the test methodology itself can
    /// detect a missing policy — not just that today's state happens to pass.
    /// Creates a throwaway table with no policy, confirms the detection query
    /// correctly flags it as unprotected, then cleans up. This is the test the
    /// RLS plan's own Session 6 exit criteria calls for: "deliberately dropping
    /// a table's RLS policy causes this test to fail — proving it actually
    /// detects regressions, not just passing trivially."
    /// </summary>
    [Fact]
    public void Detection_query_correctly_flags_an_unprotected_table()
    {
        using var connection = new SqlConnection(ConnectionString);
        connection.Open();

        using (var setup = new SqlCommand(
            "CREATE TABLE dbo.__rls_test_regression_guard (TenantId uniqueidentifier NOT NULL);",
            connection))
        {
            setup.ExecuteNonQuery();
        }

        try
        {
            var tenantIdTables = GetTenantIdBearingTables(connection);
            var protectedTables = GetTablesCoveredByActivePolicy(connection);

            Assert.Contains("dbo.__rls_test_regression_guard", tenantIdTables);
            Assert.DoesNotContain("dbo.__rls_test_regression_guard", protectedTables);
        }
        finally
        {
            using var cleanup = new SqlCommand(
                "DROP TABLE IF EXISTS dbo.__rls_test_regression_guard;", connection);
            cleanup.ExecuteNonQuery();
        }
    }

    private static List<string> GetTenantIdBearingTables()
    {
        using var connection = new SqlConnection(ConnectionString);
        connection.Open();
        return GetTenantIdBearingTables(connection);
    }

    private static List<string> GetTenantIdBearingTables(SqlConnection connection)
    {
        const string sql = @"
            SELECT s.name AS SchemaName, t.name AS TableName
            FROM sys.columns c
            JOIN sys.tables t ON c.object_id = t.object_id
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            WHERE c.name = 'TenantId'
              AND s.name NOT IN ('platform');";  // platform.Tenants is the registry itself — excluded per Session 1's exit criteria

        using var command = new SqlCommand(sql, connection);
        using var reader = command.ExecuteReader();

        var results = new List<string>();
        while (reader.Read())
            results.Add($"{reader["SchemaName"]}.{reader["TableName"]}");
        return results;
    }

    private static HashSet<string> GetTablesCoveredByActivePolicy()
    {
        using var connection = new SqlConnection(ConnectionString);
        connection.Open();
        return GetTablesCoveredByActivePolicy(connection);
    }

    private static HashSet<string> GetTablesCoveredByActivePolicy(SqlConnection connection)
    {
        const string sql = @"
            SELECT DISTINCT sc.name AS SchemaName, t.name AS TableName
            FROM sys.security_predicates sp
            JOIN sys.tables t ON sp.target_object_id = t.object_id
            JOIN sys.schemas sc ON t.schema_id = sc.schema_id
            JOIN sys.security_policies pol ON sp.object_id = pol.object_id
            WHERE pol.is_enabled = 1;";

        using var command = new SqlCommand(sql, connection);
        using var reader = command.ExecuteReader();

        var results = new HashSet<string>();
        while (reader.Read())
            results.Add($"{reader["SchemaName"]}.{reader["TableName"]}");
        return results;
    }
}