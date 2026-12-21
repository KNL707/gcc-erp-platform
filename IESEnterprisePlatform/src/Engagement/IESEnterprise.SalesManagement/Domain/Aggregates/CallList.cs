using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// SLS-25 — work queue of parties to call. Participants are claimed with an
/// atomic lease so two agents cannot take the same row (rule 5.57).
/// </summary>
public sealed class CallList : AggregateRoot<CallListId>
{
    private readonly List<CallListParticipant> _participants = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public CallListStatus Status { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    public IReadOnlyList<CallListParticipant> Participants => _participants.AsReadOnly();

    private CallList() : base(CallListId.New()) { }

    private CallList(
        CallListId id,
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        Guid createdByUserId) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        Name = name;
        Status = CallListStatus.Open;
        CreatedByUserId = createdByUserId;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public static CallList Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        Guid createdByUserId)
    {
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        if (createdByUserId == Guid.Empty)
            throw new ArgumentException("CreatedByUserId is required.", nameof(createdByUserId));

        return new CallList(
            CallListId.New(),
            tenantId,
            businessUnitId,
            name.Trim(),
            createdByUserId);
    }

    public CallListParticipant AddParticipant(
        Guid relatedEntityId,
        CallListRelatedEntityType relatedEntityType,
        string? displayName,
        int sortOrder = 0)
    {
        EnsureOpen();
        if (relatedEntityId == Guid.Empty)
            throw new ArgumentException("RelatedEntityId is required.", nameof(relatedEntityId));

        var participant = CallListParticipant.Create(
            relatedEntityId, relatedEntityType, displayName, sortOrder);
        _participants.Add(participant);
        return participant;
    }

    public CallListParticipant ClaimParticipant(
        CallListParticipantId participantId,
        Guid agentUserId,
        TimeSpan leaseDuration,
        DateTimeOffset? utcNow = null)
    {
        EnsureOpen();
        if (agentUserId == Guid.Empty)
            throw new ArgumentException("Agent user id is required.", nameof(agentUserId));
        if (leaseDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(leaseDuration), "Lease duration must be positive.");

        var participant = RequireParticipant(participantId);
        participant.Claim(agentUserId, leaseDuration, utcNow ?? DateTimeOffset.UtcNow);
        return participant;
    }

    public CallListParticipant? ClaimNext(
        Guid agentUserId,
        TimeSpan leaseDuration,
        DateTimeOffset? utcNow = null)
    {
        EnsureOpen();
        var now = utcNow ?? DateTimeOffset.UtcNow;
        var candidate = _participants
            .Where(p => p.IsClaimable(now))
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Id.Value)
            .FirstOrDefault();

        if (candidate is null)
            return null;

        candidate.Claim(agentUserId, leaseDuration, now);
        return candidate;
    }

    public void ReleaseParticipant(CallListParticipantId participantId, Guid agentUserId)
    {
        var participant = RequireParticipant(participantId);
        participant.Release(agentUserId);
    }

    public void CompleteParticipant(CallListParticipantId participantId, Guid agentUserId)
    {
        var participant = RequireParticipant(participantId);
        participant.Complete(agentUserId);
    }

    public void Close()
    {
        if (Status == CallListStatus.Closed)
            return;
        Status = CallListStatus.Closed;
        ClosedAt = DateTimeOffset.UtcNow;
    }

    private CallListParticipant RequireParticipant(CallListParticipantId id) =>
        _participants.FirstOrDefault(p => p.Id == id)
        ?? throw new SalesDomainException($"Call list participant '{id.Value}' was not found.");

    private void EnsureOpen()
    {
        if (Status != CallListStatus.Open)
            throw new SalesDomainException("Call list is closed.");
    }
}

public sealed class CallListParticipant : Entity<CallListParticipantId>
{
    public Guid RelatedEntityId { get; private set; }
    public CallListRelatedEntityType RelatedEntityType { get; private set; }
    public string? DisplayName { get; private set; }
    public int SortOrder { get; private set; }
    public CallListParticipantStatus Status { get; private set; }
    public Guid? LeaseOwnerUserId { get; private set; }
    public DateTimeOffset? LeaseExpiresAt { get; private set; }
    public DateTimeOffset? ClaimedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = Array.Empty<byte>();

    private CallListParticipant() : base(CallListParticipantId.New()) { }

    private CallListParticipant(
        CallListParticipantId id,
        Guid relatedEntityId,
        CallListRelatedEntityType relatedEntityType,
        string? displayName,
        int sortOrder) : base(id)
    {
        RelatedEntityId = relatedEntityId;
        RelatedEntityType = relatedEntityType;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        SortOrder = sortOrder;
        Status = CallListParticipantStatus.Available;
    }

    internal static CallListParticipant Create(
        Guid relatedEntityId,
        CallListRelatedEntityType relatedEntityType,
        string? displayName,
        int sortOrder) =>
        new(CallListParticipantId.New(), relatedEntityId, relatedEntityType, displayName, sortOrder);

    public bool IsClaimable(DateTimeOffset utcNow) =>
        Status == CallListParticipantStatus.Available
        || (Status == CallListParticipantStatus.Claimed
            && LeaseExpiresAt.HasValue
            && LeaseExpiresAt.Value <= utcNow);

    internal void Claim(Guid agentUserId, TimeSpan leaseDuration, DateTimeOffset utcNow)
    {
        if (Status is CallListParticipantStatus.Completed or CallListParticipantStatus.Skipped)
            throw new SalesDomainException($"Participant '{Id.Value}' is {Status} and cannot be claimed.");

        if (Status == CallListParticipantStatus.Claimed
            && LeaseOwnerUserId == agentUserId
            && LeaseExpiresAt.HasValue
            && LeaseExpiresAt.Value > utcNow)
        {
            LeaseExpiresAt = utcNow.Add(leaseDuration);
            return;
        }

        if (!IsClaimable(utcNow))
            throw new SalesDomainException(
                $"Participant '{Id.Value}' is already leased to another agent until {LeaseExpiresAt:o}.");

        Status = CallListParticipantStatus.Claimed;
        LeaseOwnerUserId = agentUserId;
        LeaseExpiresAt = utcNow.Add(leaseDuration);
        ClaimedAt = utcNow;
    }

    internal void Release(Guid agentUserId)
    {
        if (Status != CallListParticipantStatus.Claimed)
            throw new SalesDomainException($"Participant '{Id.Value}' is not claimed.");
        if (LeaseOwnerUserId != agentUserId)
            throw new SalesDomainException("Only the lease owner can release this participant.");

        Status = CallListParticipantStatus.Available;
        LeaseOwnerUserId = null;
        LeaseExpiresAt = null;
        ClaimedAt = null;
    }

    internal void Complete(Guid agentUserId)
    {
        if (Status != CallListParticipantStatus.Claimed)
            throw new SalesDomainException($"Participant '{Id.Value}' must be claimed before completion.");
        if (LeaseOwnerUserId != agentUserId)
            throw new SalesDomainException("Only the lease owner can complete this participant.");

        Status = CallListParticipantStatus.Completed;
        LeaseOwnerUserId = null;
        LeaseExpiresAt = null;
        CompletedAt = DateTimeOffset.UtcNow;
    }
}
