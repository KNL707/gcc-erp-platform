using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using IESEnterprise.Platform.Provisioning.Application.Ports;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Services;

/// <summary>
/// Creates dedicated SQL Server databases for Isolated-tier tenants.
///
/// NAMING CONVENTION — CONFIRMED AD HOC, LOCKED GOING FORWARD THIS SESSION:
///
///   Checked against the two real existing Isolated tenants:
///     slug "clarionsphere" -> actual DB is IES_Enterprise_ClarionSphere
///     slug "ies-strategy"  -> actual DB is IES_Enterprise_IESStrategy
///   Neither name is derivable from its slug by any deterministic rule
///   (mid-word capitalization, "IES" as a preserved acronym rather than
///   "Ies") — these were hand-typed at creation time, not generated.
///   Do NOT attempt to reverse-engineer or pattern-match this history.
///
///   New convention, locked from this session forward for tenants THIS
///   provisioner creates:
///
///     IES_Enterprise_{slug-verbatim}
///
///     e.g. slug "acme-holdings" -> IES_Enterprise_acme-holdings
///
///   This is deliberately simple and lossless (no casing/word-boundary
///   guessing) so it can never again diverge from what a human expects.
///   It will NOT match the two legacy tenants above — that is expected
///   and fine, because this provisioner is only ever called for tenants
///   that do not yet have a database. Existing Isolated tenants keep
///   their already-stored DedicatedConnectionString on the Tenant
///   aggregate and are never renamed or touched by this class.
///
/// ADMIN LOGIN: reuses the SAME credentials as ConnectionStrings:Platform
/// (currently "sa") but targets the "master" database to issue CREATE DATABASE.
/// This is deliberately the admin/migration login per rule R.2 — never
/// ies_app_runtime, which has no CREATE DATABASE rights and must never be
/// given them.
/// </summary>
public sealed class SqlServerIsolatedDatabaseProvisioner : IIsolatedDatabaseProvisioner
{
    private readonly string _adminMasterConnectionString;
    private readonly SqlConnectionStringBuilder _templateBuilder;
    private readonly ILogger<SqlServerIsolatedDatabaseProvisioner> _logger;

    public SqlServerIsolatedDatabaseProvisioner(
        IConfiguration configuration,
        ILogger<SqlServerIsolatedDatabaseProvisioner> logger)
    {
        _logger = logger;

        var platformConnectionString = configuration.GetConnectionString("Platform")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Platform is required to derive the admin connection used for CREATE DATABASE.");

        // Template carries server + admin credentials (sa) + options (TrustServerCertificate etc.)
        // from the Platform connection string. Database name is swapped per-call.
        _templateBuilder = new SqlConnectionStringBuilder(platformConnectionString);

        var masterBuilder = new SqlConnectionStringBuilder(platformConnectionString)
        {
            InitialCatalog = "master"
        };
        _adminMasterConnectionString = masterBuilder.ConnectionString;
    }

    public async Task<string> ProvisionDatabaseAsync(string tenantSlug, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(tenantSlug))
            throw new ArgumentException("Tenant slug must not be empty.", nameof(tenantSlug));

        var databaseName = BuildDatabaseName(tenantSlug);

        await using (var adminConnection = new SqlConnection(_adminMasterConnectionString))
        {
            await adminConnection.OpenAsync(ct);

            if (await DatabaseExistsAsync(adminConnection, databaseName, ct))
            {
                _logger.LogInformation(
                    "Database {DatabaseName} already exists for tenant {TenantSlug} — idempotent no-op, returning existing connection string.",
                    databaseName, tenantSlug);
            }
            else
            {
                _logger.LogInformation(
                    "Creating dedicated database {DatabaseName} for tenant {TenantSlug}.",
                    databaseName, tenantSlug);

                // CREATE DATABASE cannot be parameterized — the database name is
                // built exclusively from BuildDatabaseName()'s controlled character
                // set (see below), never from raw, unvalidated user input.
                var createSql = $"CREATE DATABASE [{databaseName}];";
                await using var command = new SqlCommand(createSql, adminConnection);
                command.CommandTimeout = 120;

                try
                {
                    await command.ExecuteNonQueryAsync(ct);
                }
                catch (SqlException ex) when (IsDatabaseAlreadyExists(ex))
                {
                    // Race: another concurrent redelivery created it between our
                    // existence check and CREATE DATABASE. Idempotent — treat as success.
                    _logger.LogWarning(
                        "Database {DatabaseName} was created concurrently by another provisioning attempt; treating as success.",
                        databaseName);
                }
            }
        }

        var tenantConnectionStringBuilder = new SqlConnectionStringBuilder(_templateBuilder.ConnectionString)
        {
            InitialCatalog = databaseName
        };

        return tenantConnectionStringBuilder.ConnectionString;
    }

    private static async Task<bool> DatabaseExistsAsync(SqlConnection adminConnection, string databaseName, CancellationToken ct)
    {
        const string sql = "SELECT 1 FROM sys.databases WHERE name = @DatabaseName;";
        await using var command = new SqlCommand(sql, adminConnection);
        command.Parameters.AddWithValue("@DatabaseName", databaseName);

        var result = await command.ExecuteScalarAsync(ct);
        return result is not null;
    }

    private static bool IsDatabaseAlreadyExists(SqlException ex) =>
        // SQL Server error 1801: "Database '%.*ls' already exists."
        ex.Errors.Cast<SqlError>().Any(e => e.Number == 1801);

    /// <summary>
    /// IES_Enterprise_{slug-verbatim} — locked convention, see class-level
    /// remarks for why this deliberately does NOT attempt to reproduce the
    /// ad hoc casing/word-boundary choices baked into legacy tenant DB names.
    ///
    /// Validates the slug only contains characters safe for a SQL Server
    /// identifier (letters, digits, hyphen, underscore) before building the
    /// name — CREATE DATABASE cannot be parameterized, so this validation
    /// is the actual injection guard, not a formatting nicety.
    /// </summary>
    private static string BuildDatabaseName(string tenantSlug)
    {
        var trimmed = tenantSlug.Trim();

        if (trimmed.Length == 0)
            throw new ArgumentException("Tenant slug must not be empty.", nameof(tenantSlug));

        foreach (var c in trimmed)
        {
            if (!char.IsLetterOrDigit(c) && c != '-' && c != '_')
                throw new ArgumentException(
                    $"Tenant slug '{tenantSlug}' contains character '{c}', which is not allowed in a database name. " +
                    "Only letters, digits, hyphens, and underscores are permitted.",
                    nameof(tenantSlug));
        }

        var name = "IES_Enterprise_" + trimmed;

        // SQL Server identifier limit is 128 chars; stay well clear of it.
        if (name.Length > 100)
            throw new ArgumentException(
                $"Tenant slug '{tenantSlug}' produces a database name longer than 100 characters ('{name}') — refusing to create it.",
                nameof(tenantSlug));

        return name;
    }
}