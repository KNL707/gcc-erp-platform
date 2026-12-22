namespace IESEnterprise.CustomerRelationship.Domain.ValueObjects;

/// <summary>Role of a user on an account team (SLS-16a). Persist with explicit ValueConverter.</summary>
public enum AccountTeamRole
{
    AccountOwner = 0,
    PresalesArchitect = 1,
    ExecutiveSponsor = 2,
    CustomerSuccess = 3
}

/// <summary>Buying-center role of a contact on an account (SLS-16a).</summary>
public enum BuyingRole
{
    DecisionMaker = 0,
    Influencer = 1,
    Champion = 2,
    Blocker = 3,
    EndUser = 4,
    EconomicBuyer = 5,
    TechnicalBuyer = 6
}

/// <summary>Influence weight of a buying-center contact.</summary>
public enum InfluenceLevel
{
    High = 0,
    Medium = 1,
    Low = 2
}

/// <summary>Sentiment of a buying-center contact toward the deal/vendor.</summary>
public enum Sentiment
{
    Positive = 0,
    Neutral = 1,
    Unfavourable = 2
}

/// <summary>CM-3 — max parent-chain depth for Account hierarchy.</summary>
public static class AccountHierarchyLimits
{
    public const int MaxDepth = 5;
}
