using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace IESEnterprise.McpServer.Tools;

/// <summary>
/// SLS-13 — SalesOrder agent tools. Confirm raises commission path; cancel is staff UI only.
/// </summary>
[McpServerToolType]
public static class SalesOrderTools
{
    [McpServerTool(Name = "sales_list_orders"), Description(
        "Lists Sales Orders for the active business unit (number, status, totals)." )]
    public static async Task<IReadOnlyList<SalesOrderListItemDto>> SalesListOrders(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        CancellationToken ct = default)
    {
        var result = await api.ListSalesOrdersAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct);
        return result ?? [];
    }

    [McpServerTool(Name = "sales_get_order"), Description(
        "Gets Sales Order detail including lines.")]
    public static Task<SalesOrderDetailDto?> SalesGetOrder(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid salesOrderId,
        CancellationToken ct = default) =>
        api.GetSalesOrderAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, salesOrderId, ct);

    [McpServerTool(Name = "sales_confirm_order"), Description(
        "Confirms a Draft Sales Order (triggers SalesOrderConfirmed → commission when plan applies). " +
        "Does not cancel orders — use the Orders UI for cancel.")]
    public static async Task SalesConfirmOrder(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid salesOrderId,
        CancellationToken ct = default)
    {
        await api.ConfirmSalesOrderAsync(
            context.RequireBearerToken(), tenantSlug, salesOrderId,
            new SalesOrderActionRequest(tenantId, businessUnitId), ct);
    }
}
