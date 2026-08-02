namespace IESEnterprise.Web.Models;

/// <summary>
/// Represents the form data submitted by the AddQuoteLineForm component.
/// Values are passed to AddLineAsync in QuoteWorkspace to create a new quote line.
/// </summary>
public sealed record AddQuoteLineFormResult(
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId);
