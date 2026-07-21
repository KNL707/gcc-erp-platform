namespace IESEnterprise.SalesManagement.Domain.Exceptions;

// FIX: SalesDomainException is sealed in this codebase — nothing can derive
// from it. These now derive from Exception directly instead.

public sealed class PricingMethodNotEditableException(Guid productId)
    : Exception($"Product {productId}'s pricing method is not editable (IsPricingMethodEditable = false).");

public sealed class PriceNotEditableException(Guid productId)
    : Exception($"Product {productId}'s price is not editable (IsPriceEditable = false).");

public sealed class ProductNotFoundException(Guid productId)
    : Exception($"Product {productId} was not found.");

public sealed class ProductFamilyNotFoundException(Guid productFamilyId)
    : Exception($"Product family {productFamilyId} was not found.");