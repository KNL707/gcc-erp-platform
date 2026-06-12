using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Queries;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

/// <summary>
/// Handles the CampaignResponseRecorded cross-context event published by the
/// CampaignManagement bounded context via the MassTransit Transactional Outbox.
/// Creates a CRM Lead for the responding contact (nurture path — ADR-005).
///
/// Dispatches via SystemCreateLeadCommand / SystemGetContactQuery (ISystemCommand)
/// so AuthorisationBehaviour bypasses the user permission check — this consumer
/// runs on a background thread with no authenticated HTTP principal.
/// </summary>
public sealed class CampaignResponseRecordedConsumer
    : IConsumer<CampaignResponseRecorded>
{
    private readonly IMediator _mediator;

    public CampaignResponseRecordedConsumer(IMediator mediator)
    {
        _mediator = mediator;
    }

    public async Task Consume(ConsumeContext<CampaignResponseRecorded> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        // Unsubscribed contacts are not nurtured — respect opt-out immediately
        if (string.Equals(evt.ResponseType, "Unsubscribed", StringComparison.OrdinalIgnoreCase))
        { 
            Console.WriteLine($"[SKIP] CampaignResponse {evt.CampaignResponseId} is Unsubscribed.");
            return;
        }
            

        // Resolve AccountId from the contact so the lead carries full linkage.
        // Uses SystemGetContactQuery to bypass AuthorisationBehaviour.
        // Non-fatal if lookup fails — lead is still created with ContactId only.
        Guid? accountId = null;
        try
        {
            var contact = await _mediator.Send(
                new SystemGetContactQuery(evt.TenantId, evt.ContactId), ct);

            accountId = contact?.AccountId;
        }
        catch (Exception ex)
        {
            // Contact not found or unavailable — proceed without AccountId
            Console.WriteLine($"[WARN] SystemGetContactQuery failed for ContactId={evt.ContactId}: {ex.Message}. Proceeding without AccountId.");
        }

        var description = $"Campaign nurture lead. Campaign={evt.CampaignId} " +
                          $"Response={evt.ResponseType} ResponseId={evt.CampaignResponseId}";

        try
        {
            await _mediator.Send(
                new SystemCreateLeadCommand(
                    TenantId: evt.TenantId,
                    BusinessUnitId: evt.BusinessUnitId,
                    Description: description,
                    Source: "CampaignResponse",
                    AccountId: accountId,
                    ContactId: evt.ContactId),
                ct);

            Console.WriteLine($"[INFO] Successfully dispatched SystemCreateLeadCommand for CampaignResponse {evt.CampaignResponseId}");
        }
        catch (Exception ex)
        {
            // Explicit error logging so failures are visible in application logs
            Console.WriteLine($"[ERROR] Failed to create Lead from CampaignResponse {evt.CampaignResponseId}: {ex}");
            throw; // Re-throw so MassTransit can retry/dead-letter properly
        }
    }
}

// ── System-scoped commands ────────────────────────────────────────────────────
// Implement ISystemCommand<T> instead of ICommand<T>.
// AuthorisationBehaviour passes them through without a user principal check.
// MUST be dispatched only from infrastructure components (consumers, seeders).
// MUST NOT be used from Blazor screens or API endpoint handlers.

/// <summary>Dispatched by CampaignResponseRecordedConsumer only.</summary>
public sealed record SystemCreateLeadCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Description,
    string Source,
    Guid? AccountId = null,
    Guid? ContactId = null) : ISystemCommand<Guid>;

internal sealed class SystemCreateLeadHandler(
    ILeadRepository leadRepository) : IRequestHandler<SystemCreateLeadCommand, Guid>
{
    public async Task<Guid> Handle(SystemCreateLeadCommand cmd, CancellationToken ct)
    {
        // ✅ Wrap raw Guids in Value Objects to satisfy Domain invariants and EF Core converters
        var tenantId = new TenantId(cmd.TenantId);
        //var businessUnitId = new BusinessUnitId(cmd.BusinessUnitId);

        if (!Enum.TryParse<LeadSource>(cmd.Source, ignoreCase: true, out var source))
            source = LeadSource.Unknown;

        var accountId = cmd.AccountId.HasValue ? new AccountId(cmd.AccountId.Value) : null;
        var contactId = cmd.ContactId.HasValue ? new ContactId(cmd.ContactId.Value) : null;

        // Use Domain Factory Method
        var lead = Lead.Create(tenantId, cmd.BusinessUnitId, cmd.Description,
                               source, accountId, contactId);

        await leadRepository.AddAsync(lead, ct);

        Console.WriteLine($"[SUCCESS] Lead {lead.Id.Value} created from CampaignResponse. Tenant={cmd.TenantId}, BU={cmd.BusinessUnitId}, Contact={cmd.ContactId}");

        return lead.Id.Value;
    }
}

/// <summary>Dispatched by CampaignResponseRecordedConsumer only.</summary>
public sealed record SystemGetContactQuery(
    Guid TenantId,
    Guid ContactId) : ISystemCommand<ContactResponse?>;

internal sealed class SystemGetContactHandler(
    IContactRepository contactRepository) : IRequestHandler<SystemGetContactQuery, ContactResponse?>
{
    public async Task<ContactResponse?> Handle(SystemGetContactQuery q, CancellationToken ct)
    {
        // ✅ Wrap raw Guids in Value Objects
        var contactId = new ContactId(q.ContactId);
        var tenantId = new TenantId(q.TenantId);

        var contact = await contactRepository.FindByIdAsync(
            contactId,
            tenantId,
            ct);

        if (contact is null) return null;
        var accountId = contact.AccountId.Value;
        // ✅ Safe null propagation for nullable Value Objects (AccountId, Email, Phone)
        return new ContactResponse(
            contact.Id.Value,
            accountId,
            contact.FullName,
            contact.FirstName,
            contact.LastName,
            contact.JobTitle,
            contact.Email?.Value,
            contact.Phone?.Value,
            contact.IsPrimary,
            contact.IsActive,
            contact.CreatedAt);
    }
}