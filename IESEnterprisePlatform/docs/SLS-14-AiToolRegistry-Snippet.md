# SLS-14 — AiToolRegistry paste (local)

File: `src/Presentation/IESEnterprise.Web/Services/AI/AiToolRegistry.cs`  
Place near existing `sales_*` registrations inside `Build()`.

```csharp
// ── Sales Q2C (SLS-13/14) ───────────────────────────────────────────────

Register("sales_issue_quote",
    "Issues a Draft quote (status becomes Issued). Does NOT approve discounts.",
    isWrite: true,
    Schema(("quoteId", "string", true)),
    async (a, ct) =>
    {
        await SalesQuoteAssistTools.SalesIssueQuote(
            Ctx(), _api, Slug(), Tenant(), Bu(), a.GetProperty("quoteId").GetGuid(), ct);
        return null;
    },
    buildPendingAction: async (a, ct) => new AiPendingAction(
        "sales_issue_quote",
        [new AiEntityDiffGroup("Quote", a.GetProperty("quoteId").GetGuid(), false,
            [new AiFieldDiff("Status", "Draft", "Issued")])],
        "Issues this draft quote. Does not approve discounts."));

Register("sales_issue_public_link",
    "Mints a public buyer link for an Issued quote. Does not accept or approve.",
    isWrite: true,
    Schema(("quoteId", "string", true)),
    async (a, ct) => await SalesQuoteAssistTools.SalesIssuePublicLink(
        Ctx(), _api, Slug(), Tenant(), Bu(), a.GetProperty("quoteId").GetGuid(), ct),
    buildPendingAction: async (a, ct) => new AiPendingAction(
        "sales_issue_public_link",
        [new AiEntityDiffGroup("Quote", a.GetProperty("quoteId").GetGuid(), false,
            [new AiFieldDiff("Public link", "(none)", "Mint / re-mint")])],
        "Creates or rotates the public buyer link for this quote."));

Register("sales_list_orders",
    "Lists sales orders for the active business unit.",
    isWrite: false, Schema(),
    async (a, ct) => await SalesOrderTools.SalesListOrders(
        Ctx(), _api, Slug(), Tenant(), Bu(), ct));

Register("sales_get_order",
    "Gets sales order detail including lines.",
    isWrite: false,
    Schema(("salesOrderId", "string", true)),
    async (a, ct) => await SalesOrderTools.SalesGetOrder(
        Ctx(), _api, Slug(), Tenant(), a.GetProperty("salesOrderId").GetGuid(), ct));

Register("sales_confirm_order",
    "Confirms a Draft sales order (may create commission when a plan applies).",
    isWrite: true,
    Schema(("salesOrderId", "string", true)),
    async (a, ct) =>
    {
        await SalesOrderTools.SalesConfirmOrder(
            Ctx(), _api, Slug(), Tenant(), Bu(), a.GetProperty("salesOrderId").GetGuid(), ct);
        return null;
    },
    buildPendingAction: async (a, ct) => new AiPendingAction(
        "sales_confirm_order",
        [new AiEntityDiffGroup("SalesOrder", a.GetProperty("salesOrderId").GetGuid(), false,
            [new AiFieldDiff("Status", "Draft", "Confirmed")])],
        "Confirms this draft order."));
```

Ensure `using IESEnterprise.McpServer.Tools;` is present.
