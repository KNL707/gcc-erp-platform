using System.ComponentModel;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;

namespace IESEnterprise.McpServer.Tools;

// Routes and DTO shapes below CONFIRMED against the real ApiClient.cs
// uploaded this session — every method here has a matching, verified
// counterpart in that file. No remaining unverified Sales tools.
[McpServerToolType]
public static class SalesTools
{
    // ── D2: read-only ────────────────────────────────────────────────────

    [McpServerTool, Description("Lists CPQ products for a tenant/business unit.")]
    public static async Task<IReadOnlyList<ProductSummaryDto>> SalesListProducts(
        McpToolContext context, McpApiClient api, string tenantSlug,
        Guid tenantId, Guid businessUnitId, string? statusFilter = null, CancellationToken ct = default)
    {
        var result = await api.ListProductsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, statusFilter, ct);
        return result ?? [];
    }

    [McpServerTool, Description("Lists priced entries in a specific Price Book.")]
    public static async Task<IReadOnlyList<PriceBookEntryDto>> SalesGetPriceBookEntries(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid priceBookId, CancellationToken ct = default)
    {
        var result = await api.GetPriceBookEntriesAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, priceBookId, ct);
        return result ?? [];
    }

    [McpServerTool, Description("Gets full quote detail including all lines.")]
    public static Task<QuoteDetailDto?> SalesGetQuoteDetail(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid quoteId, CancellationToken ct = default) =>
        api.GetQuoteDetailAsync(context.RequireBearerToken(), tenantSlug, tenantId, quoteId, ct);

    // ── D3: write ────────────────────────────────────────────────────────
    // Hard gate cleared per D1: CreateQuoteCommand no longer accepts a
    // client-supplied QuoteNumber — it's generated atomically server-side
    // via GenerateDocumentNumberCommand at save time (see SalesCommands.cs).
    // This tool cannot reintroduce N6 even if called rapidly/repeatedly.

    [McpServerTool, Description("Creates a new Quote. Quote number is generated server-side automatically — never supplied by the caller.")]
    public static Task<Guid> SalesCreateQuote(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, DateOnly validUntil,
        Guid? opportunityId = null, string? notes = null, Guid? accountId = null,
        Guid? contactId = null, Guid? salesRepUserId = null, Guid? priceBookId = null,
        CancellationToken ct = default) =>
        api.CreateQuoteAsync(context.RequireBearerToken(), tenantSlug, new CreateQuoteRequest(
            tenantId, businessUnitId, opportunityId, validUntil, notes,
            accountId, contactId, salesRepUserId, priceBookId), ct);

    // Confirmed against real ApiClient.cs.SetQuotePriceBookAsync. Separate
    // from CreateQuote's own optional priceBookId — this exists specifically
    // to CHANGE a quote's price book after creation. Given N2's lesson
    // (silently-dropped PriceBookId caused unpriced lines elsewhere in this
    // codebase), calling this explicitly before adding lines — rather than
    // assuming CreateQuote's priceBookId "stuck" — is the safer sequence
    // when in doubt.
    [McpServerTool, Description(
        "Sets or changes an existing Quote's Price Book. Do this before adding lines " +
        "if you want them priced against a specific book, rather than assuming the " +
        "book passed at quote creation is still in effect.")]
    public static Task SalesSetQuotePriceBook(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid quoteId, Guid priceBookId,
        CancellationToken ct = default) =>
        api.SetQuotePriceBookAsync(context.RequireBearerToken(), tenantSlug, quoteId,
            new SetQuotePriceBookRequest(tenantId, businessUnitId, priceBookId), ct);

    // priceBookId is a REQUIRED tool parameter (not defaulted to null) even
    // though the underlying DTO allows null — deliberately, per the plan's
    // N2 lesson: v14's product-picker bug was a UI call site silently never
    // passing PriceBookId through despite the field existing on the type.
    // Making the model supply it explicitly here, every call, is the direct
    // countermeasure to that exact failure mode recurring in a new layer.
    //
    // Constructor call uses NAMED arguments deliberately — the real
    // AddQuoteLineRequest has ProductId BEFORE PriceBookId positionally,
    // opposite of this tool's own parameter order. A positional call here
    // previously put both GUIDs in the wrong slots silently; named
    // arguments make this immune to that regardless of future reordering.
    [McpServerTool, Description("Adds a line to an existing Quote. priceBookId must be supplied explicitly — omitting it produces an unpriced manual-entry line, which is very rarely what's intended.")]
    public static async Task SalesAddQuoteLine(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid quoteId, string description,
        int quantity, decimal unitPrice, Guid priceBookId, Guid? productId = null,
        CancellationToken ct = default) =>
        await api.AddQuoteLineAsync(context.RequireBearerToken(), tenantSlug, quoteId, new AddQuoteLineRequest(
            TenantId: tenantId, BusinessUnitId: businessUnitId, Description: description,
            Quantity: quantity, UnitPrice: unitPrice, ProductId: productId, PriceBookId: priceBookId), ct);

    // Route confirmed against real ApiClient.cs.ListPriceBooksAsync
    // (GET /api/sales/price-books). DTO shape (PriceBookSummaryDto) was
    // wrong in an earlier placeholder version — corrected this session.
    [McpServerTool, Description("Lists Price Books available for a business unit.")]
    public static async Task<IReadOnlyList<PriceBookSummaryDto>> SalesListPriceBooks(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var result = await api.ListPriceBooksAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct);
        return result ?? [];
    }

    // Route confirmed against real ApiClient.cs.GetProductDetailAsync
    // (GET /api/sales/products/{id}?tenantId=). DTO shape (ProductDetailDto
    // and its nested Attributes/CostTiers/Bundle/Tags) was wrong in an
    // earlier placeholder version — corrected this session.
    [McpServerTool, Description("Gets full product detail — attributes, cost tiers, bundle components, category, tags.")]
    public static Task<ProductDetailDto?> SalesGetProductDetail(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid productId, CancellationToken ct = default) =>
        api.GetProductDetailAsync(context.RequireBearerToken(), tenantSlug, tenantId, productId, ct);
}