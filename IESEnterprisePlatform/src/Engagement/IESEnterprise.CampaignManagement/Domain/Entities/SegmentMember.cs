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
    public string? Email { get; private set; }

    // WA-4 Part 2 (Productivity Gap Closure Plan, Track 5) — additive,
    // nullable, rule 5.24. Captured at add-time for the EXACT same reason
    // Email already is (see the class-level rationale this mirrors):
    // ADR-004 forbids a cross-context CRM lookup at send time, so whatever
    // address a recipient needs for a given channel must be captured when
    // they're added to the segment, not resolved later by
    // CampaignSendWorker/WorkflowStepExecutor reaching into CRM.
    public string? WhatsAppNumber { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    internal static SegmentMember Create(Guid contactId, string? email, string? whatsAppNumber = null)
    {
        
        return new()
        {
            Id = SegmentMemberId.New(),
            ContactId = contactId,
            Email = email,
            WhatsAppNumber = whatsAppNumber,
            AddedAt = DateTimeOffset.UtcNow
        };
    }

}