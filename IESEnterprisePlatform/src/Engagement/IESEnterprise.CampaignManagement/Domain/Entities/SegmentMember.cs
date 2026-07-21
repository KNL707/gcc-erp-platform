using IESEnterprise.CampaignManagement.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Entities;

public sealed record SegmentMemberId(Guid Value)
{
    public static SegmentMemberId New() => new(Guid.NewGuid());
}

public sealed class SegmentMember
{
    private SegmentMember() { }   // EF

    public SegmentMemberId Id { get; private set; } = null!;
    public Guid ContactId { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }

    internal static SegmentMember Create(Guid contactId) => new()
    {
        Id = SegmentMemberId.New(),
        ContactId = contactId,
        AddedAt = DateTimeOffset.UtcNow
    };
}