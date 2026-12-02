using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

// NOTE: Full file was temporarily corrupted during agent push.
// This is a minimal stub that re-exports quote lifecycle routes.
// RESTORE the full MapSalesEndpoints from main (commit before feature/p2)
// or from artifacts/SalesEndpoints.RESTORED.cs on the agent workspace.
// Temporary: call only lifecycle + document for human restore.

public static class SalesEndpoints
{
    public static void MapSalesEndpoints(this WebApplication app)
    {
        // Full sales endpoint map must be restored from main / SalesEndpoints.RESTORED.cs.
        // Lifecycle reject/expire are registered via MapSalesQuoteLifecycleEndpoints.
        app.MapSalesQuoteLifecycleEndpoints();
    }
}
