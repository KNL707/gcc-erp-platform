using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

/// <summary>
/// Records an explicit business-level response from a contact against a campaign.
/// This aggregate is immutable once created — responses are facts, not editable records.
///
/// Phase 1: Manually recorded via API. Phase 2: Automated via webhook integration.
///
/// On creation, raises <see cref="CampaignResponseRecorded"/> — a cross-context integration
/// event consumed by CRM to create or update a Lead (Nurture Campaign path).
///
/// Invariants:
/// - ContactId, CampaignId, and ResponseType are required and immutable.
/// - Membership validation (contact is part of the campaign) is the Application layer's
///   responsibility — the aggregate cannot perform cross-context queries.
/// </summary>
public sealed class CampaignResponse : AggregateRoot<CampaignResponseId>
{
    public TenantId      TenantId       { get; private set; } = null!;
    public Guid          BusinessUnitId { get; private set; }

    /// <summary>
    /// The campaign this response belongs to.
    /// Can reference either a SingleSendCampaignId or WorkflowCampaignId by convention —
    /// stored as raw Guid since Campaign Management has two campaign aggregate types.
    /// </summary>
    public Guid          CampaignId     { get; private set; }

    public Guid          ContactId      { get; private set; }
    public ResponseType  ResponseType   { get; private set; }
    public string?       Notes          { get; private set; }
    public DateTimeOffset RecordedAt    { get; private set; }

    // EF Core constructor
    private CampaignResponse() : base(new CampaignResponseId(Guid.NewGuid())) { }

    private CampaignResponse(
        CampaignResponseId id,
        TenantId           tenantId,
        Guid               businessUnitId,
        Guid               campaignId,
        Guid               contactId,
        ResponseType       responseType,
        string?            notes) : base(id)
    {
        TenantId       = tenantId;
        BusinessUnitId = businessUnitId;
        CampaignId     = campaignId;
        ContactId      = contactId;
        ResponseType   = responseType;
        Notes          = notes?.Trim();
        RecordedAt     = DateTimeOffset.UtcNow;
    }

    public static CampaignResponse Record(
        TenantId     tenantId,
        Guid         businessUnitId,
        Guid         campaignId,
        Guid         contactId,
        ResponseType responseType,
        string?      notes = null)
    {
        if (businessUnitId == Guid.Empty)
            throw new CampaignDomainException("BusinessUnitId is required for a campaign response.");

        if (campaignId == Guid.Empty)
            throw new CampaignDomainException("CampaignId is required for a campaign response.");

        if (contactId == Guid.Empty)
            throw new CampaignDomainException("ContactId is required for a campaign response.");

        var response = new CampaignResponse(
            CampaignResponseId.New(), tenantId, businessUnitId,
            campaignId, contactId, responseType, notes);

        // Cross-context integration event — consumed by CRM via MassTransit Outbox
        response.RaiseDomainEvent(new CampaignResponseRecorded(
            response.Id.Value,
            tenantId.Value,
            businessUnitId,
            campaignId,
            contactId,
            responseType,
            DateTimeOffset.UtcNow));

        return response;
    }
}
