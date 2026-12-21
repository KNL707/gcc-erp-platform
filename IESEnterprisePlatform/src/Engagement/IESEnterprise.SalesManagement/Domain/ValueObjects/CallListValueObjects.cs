namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record CallListId(Guid Value)
{
    public static CallListId New() => new(Guid.NewGuid());
}

public sealed record CallListParticipantId(Guid Value)
{
    public static CallListParticipantId New() => new(Guid.NewGuid());
}

public enum CallListStatus
{
    Open = 1,
    Closed = 2
}

public enum CallListParticipantStatus
{
    Available = 1,
    Claimed = 2,
    Completed = 3,
    Skipped = 4
}

/// <summary>
/// Discriminator for who is being called — Guid only, no FK (rule 5.45).
/// </summary>
public enum CallListRelatedEntityType
{
    Lead = 1,
    Account = 2,
    Contact = 3,
    Customer = 4,
    Opportunity = 5
}
