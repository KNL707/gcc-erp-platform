# Fix CS0029 / CS4010 — sales_issue_quote / sales_add_bundle_to_quote

`Register` invoke is `Func<JsonElement, CancellationToken, Task<object?>>`.

`SalesIssueQuote` / `SalesAddBundleToQuote` return `Task` (void). Do **not** write:

```csharp
async (a, ct) => await SalesQuoteAssistTools.SalesIssueQuote(...),
```

Use:

```csharp
            async (a, ct) =>
            {
                await SalesQuoteAssistTools.SalesIssueQuote(
                    context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                    quoteId: a.GetProperty("quoteId").GetGuid(), ct: ct);
                return null;
            },
```

Same for `SalesAddBundleToQuote` (await then `return null`).

Full fixed registry copy: Grok artifacts `AiToolRegistry.P6-full.cs`.
