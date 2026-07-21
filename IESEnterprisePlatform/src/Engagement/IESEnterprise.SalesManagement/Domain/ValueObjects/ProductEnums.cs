namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public enum PricingMethod
{
    List,
    Block,
    PercentOfTotal,
    CostPlus,
    AttributeBased
}

public enum ProductAttributeType
{
    String,
    Integer,
    Decimal,
    Boolean,
    SelectList
}

public enum SubscriptionPricingType
{
    OneTime,
    Recurring
}

public enum BlockPricingDimension
{
    Quantity,
    Revenue,
    CustomAttribute
}

public enum PercentOfTotalBase
{
    List,
    NetTotal,
    Custom
}

public enum TermDiscountLevel
{
    Quote,
    Order,
    Subscription
}

public enum AssetConversionBehavior
{
    OnePerQuoteLine,
    OnePerQuantity,
    None
}

public enum AssetAmendmentBehavior
{
    AddOn,
    Upgrade,
    Renewal
}

public enum SubscriptionType
{
    Renewable,
    OneTime
}

public enum ChargeType
{
    OneTime,
    Recurring,
    Usage
}

public enum BillingType
{
    Invoice,
    CreditMemo,
    DebitMemo
}

public enum DiscountType
{
    Standard,
    Partner,
    Compound
}

public enum RollUpPricingBehavior
{
    Sum,              
    ParentPriceOnly,  
    Custom            
}