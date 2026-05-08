using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

/// <summary>
/// A named, reusable audience definition that campaigns reference by ID.
/// Owns only metadata and a source reference — the actual contact resolution
/// is delegated to the CRM context at execution time.
///
/// Invariants:
/// - Name is required.
/// - An archived segment cannot be modified.
/// - A segment can be reused across multiple campaigns; archiving does not affect
///   campaigns already referencing it (historical reference integrity).
/// </summary>
public sealed class CampaignSegment : AggregateRoot<CampaignSegmentId>
{
    public TenantId       TenantId        { get; private set; } = null!;
    public Guid           BusinessUnitId  { get; private set; }
    public string         Name            { get; private set; } = null!;
    public string?        Description     { get; private set; }
    public SegmentSource  Source          { get; private set; } = null!;
    public SegmentStatus  Status          { get; private set; }
    public DateTimeOffset CreatedAt       { get; private set; }
    public DateTimeOffset LastModifiedAt  { get; private set; }

    // EF Core constructor
    private CampaignSegment() : base(new CampaignSegmentId(Guid.NewGuid())) { }

    private CampaignSegment(
        CampaignSegmentId id,
        TenantId          tenantId,
        Guid              businessUnitId,
        string            name,
        string?           description,
        SegmentSource     source) : base(id)
    {
        TenantId       = tenantId;
        BusinessUnitId = businessUnitId;
        Name           = name;
        Description    = description;
        Source         = source;
        Status         = SegmentStatus.Active;
        CreatedAt      = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    public static CampaignSegment Create(
        TenantId      tenantId,
        Guid          businessUnitId,
        string        name,
        SegmentSource source,
        string?       description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Segment name is required.");

        if (businessUnitId == Guid.Empty)
            throw new CampaignDomainException("BusinessUnitId is required for CampaignSegment.");

        var segment = new CampaignSegment(
            CampaignSegmentId.New(), tenantId, businessUnitId,
            name.Trim(), description?.Trim(), source);

        segment.RaiseDomainEvent(new CampaignSegmentCreated(
            segment.Id.Value, tenantId.Value,
            name, source.SourceType, source.ExternalReferenceId,
            DateTimeOffset.UtcNow));

        return segment;
    }

    public void Archive()
    {
        if (Status == SegmentStatus.Archived) return;

        Status         = SegmentStatus.Archived;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new CampaignSegmentArchived(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    private void GuardNotArchived()
    {
        if (Status == SegmentStatus.Archived)
            throw new CampaignDomainException($"Segment '{Name}' is archived and cannot be modified.");
    }
}
