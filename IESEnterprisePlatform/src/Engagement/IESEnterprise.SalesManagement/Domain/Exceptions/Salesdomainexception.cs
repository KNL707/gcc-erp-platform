using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Exceptions;

public sealed class SalesDomainException : Exception
{
    public SalesDomainException(string message) : base(message) { }
    public SalesDomainException(string message, Exception inner) : base(message, inner) { }

}

public sealed class QuoteNotFoundException : Exception
{
    public QuoteNotFoundException(QuoteId id)
        : base($"Quote '{id.Value}' was not found.") { }
}

public sealed class SalesTerritoryNotFoundException : Exception
{
    public SalesTerritoryNotFoundException(SalesTerritoryId id)
        : base($"SalesTerritory '{id.Value}' was not found.") { }
}

public sealed class SalesMethodNotFoundException : Exception
{
    public SalesMethodNotFoundException(SalesMethodId id)
        : base($"SalesMethod '{id.Value}' was not found.") { }
}

public sealed class PriceListNotFoundException : Exception
{
    public PriceListNotFoundException(PriceListId id)
        : base($"PriceList '{id.Value}' was not found.") { }
}

