namespace IESEnterprise.SalesManagement.Domain.Exceptions;

public sealed class SalesDomainException : Exception
{
    public SalesDomainException(string message) : base(message) { }
    public SalesDomainException(string message, Exception inner) : base(message, inner) { }
}