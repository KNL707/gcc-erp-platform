using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Session 2 (RLS_Standard_Pool_Plan_Tenancy_v2.md) — sets SESSION_CONTEXT('TenantId', ...)
/// on every connection opened against the Pool database, so the RLS predicate
/// functions built in Sessions 3–4 have something to actually filter on.
///
/// Registration rule (see the [Context]Extensions.cs registration example below):
/// attach this interceptor ONLY when the connection string just resolved for this
/// DbContext instance equals ConnectionStrings:Pool — never for Isolated-tier
/// connections. Each Isolated tenant's dedicated database contains only that
/// tenant's rows already; setting SESSION_CONTEXT there is unnecessary (not
/// harmful, just a pointless round-trip), and the whole point of this mechanism
/// is specifically to protect the shared Pool database.
///
/// Deliberately compares the resolved connection string against configuration
/// directly, rather than changing ITenantConnectionResolver's return type to
/// also expose tenant tier — keeps the existing interface contract (used
/// everywhere else in the codebase) completely untouched. See ADR-004 spirit:
/// smallest possible blast radius for a cross-cutting change.
///
/// Uses sp_set_session_context (not SET CONTEXT_INFO) — supports named key/value
/// pairs and, critically, @read_only = 1 locks the value for the rest of the
/// session so no later query on the same connection can silently overwrite its
/// own tenant scope mid-session.
/// </summary>
public sealed class PoolTenantConnectionInterceptor(
    ITenantContext tenantContext,
    ILogger<PoolTenantConnectionInterceptor> logger) : DbConnectionInterceptor
{
    private const string SetSessionContextSql =
        "EXEC sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 1;";
    /// <summary>
    /// Sets the SESSION_CONTEXT('TenantId', ...) on every connection opened against the Pool database synchronously.
    /// </summary>
    /// <param name="connection"></param>
    /// <param name="eventData"></param>
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        SetSessionContext(connection);
        base.ConnectionOpened(connection, eventData);
    }
    /// <summary>
    /// Sets the SESSION_CONTEXT('TenantId', ...) on every connection opened against the Pool database asynchronously.
    /// </summary>
    /// <param name="connection"></param>
    /// <param name="eventData"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await SetSessionContextAsync(connection, cancellationToken);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    private void SetSessionContext(DbConnection connection)
    {
        if (!tenantContext.IsResolved)
        {
            LogUnresolvedWarning();
            return;
        }

        using var command = connection.CreateCommand();
        command.CommandText = "EXEC sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 1;";
        var param = command.CreateParameter();
        param.ParameterName = "@tenantId";
        param.Value = tenantContext.CurrentTenantId.Value;
        command.Parameters.Add(param);
        command.ExecuteNonQuery();
    }

    private async Task SetSessionContextAsync(DbConnection connection, CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
        {
            LogUnresolvedWarning();
            return;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "EXEC sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 1;";
        var param = command.CreateParameter();
        param.ParameterName = "@tenantId";
        param.Value = tenantContext.CurrentTenantId.Value;
        command.Parameters.Add(param);
        await command.ExecuteNonQueryAsync(ct);
    }

    private void AddTenantIdParameter(DbCommand command)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@tenantId";
        parameter.Value = tenantContext.CurrentTenantId.Value;
        command.Parameters.Add(parameter);
    }

    // Fails OPEN to "no rows visible" rather than "wrong tenant's rows visible" —
    // an RLS predicate comparing against a NULL/unset SESSION_CONTEXT value returns
    // zero rows, never another tenant's rows. Still worth loud logging: a connection
    // opened with no resolved tenant against the Pool database is itself a bug
    // somewhere upstream (this should never legitimately happen once tenant
    // resolution has run).
    private void LogUnresolvedWarning() =>
        logger.LogWarning(
            "PoolTenantConnectionInterceptor: a connection was opened against the Pool " +
            "database with no resolved tenant context. SESSION_CONTEXT('TenantId') was NOT " +
            "set. Any RLS-protected query on this connection will return zero rows for every " +
            "table — not another tenant's rows — but this should not be happening at all.");
}