using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Queries;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using MediatR;
using Microsoft.Identity.Client;
using AccountId = IESEnterprise.CustomerRelationship.Domain.ValueObjects.AccountId;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

/// <summary>
/// Handles CampaignResponseRecorded cross-context event.
/// Creates a CRM Lead and auto-qualifies or auto-disqualifies it based on ResponseType.
///
/// Qualification rules:
///   Interested, RequestedDemo, Clicked, LinkClicked, FormSubmitted → Qualify
///   Unsubscribed, Bounced, SpamReported                            → Disqualify
///   Everything else (e.g. Opened)                                  → Leave as New
/// </summary>
public sealed class CampaignResponseRecordedConsumer : IConsumer<CampaignResponseRecorded>
{
    // Response types that indicate buying intent → auto-qualify
    private static readonly HashSet<string> QualifyingResponses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Interested", "RequestedDemo", "Clicked", "LinkClicked", "FormSubmitted"
    };

    // Response types that indicate disengagement → auto-disqualify
    private static readonly HashSet<string> DisqualifyingResponses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Unsubscribed", "Bounced", "SpamReported"
    };

    private readonly IMediator _mediator;

    public CampaignResponseRecordedConsumer(IMediator mediator)
        => _mediator = mediator;

    public async Task Consume(ConsumeContext<CampaignResponseRecorded> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        // ── Idempotency guard ────────────────────────────────────────────────
        // Outbox delivery is at-least-once (CampaignOutboxPublisher retries on
        // failure). Without this check, a redelivered CampaignResponseRecorded
        // would create a SECOND Lead, auto-qualify it, and auto-convert it to
        // a SECOND Opportunity — a real data-integrity risk, not cosmetic.
        //
        // The CampaignResponseId is embedded in the Lead's Description at
        // creation time (see below). Checking for an existing Lead with that
        // marker before creating a new one makes this consumer safe to
        // re-deliver without any schema change.
        var responseMarker = $"ResponseId={evt.CampaignResponseId}";
        try
        {
            var alreadyProcessed = await _mediator.Send(
                new SystemFindLeadByResponseMarkerQuery(evt.TenantId, evt.BusinessUnitId, responseMarker), ct);

            if (alreadyProcessed)
            {
                Console.WriteLine(
                    $"[INFO] CampaignResponse {evt.CampaignResponseId} already processed " +
                    "(Lead exists with matching marker) — skipping duplicate delivery.");
                return;
            }
        }
        catch (Exception ex)
        {
            // If the idempotency check itself fails, do NOT silently proceed to
            // create a duplicate — fail loudly so MassTransit retries the whole
            // message rather than risk a double-create.
            Console.WriteLine(
                $"[ERROR] Idempotency check failed for CampaignResponse {evt.CampaignResponseId}: {ex}");
            throw;
        }

        // Resolve contact to get AccountId and display name
        Guid? accountId = null;
        string contactName = string.Empty;
        ContactResponse? contact = null;
        try
        {
            contact = await _mediator.Send(
                new SystemGetContactQuery(evt.TenantId, evt.ContactId), ct);
            accountId = contact?.AccountId;
            contactName = contact is not null
                ? $"{contact.FirstName} {contact.LastName}".Trim()
                : string.Empty;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[WARN] SystemGetContactQuery failed for ContactId={evt.ContactId}: {ex.Message}");
        }

        // Build a human-readable description
        var nameLabel = string.IsNullOrWhiteSpace(contactName) ? "Unknown contact" : contactName;
        var description =
            $"{nameLabel} responded {evt.ResponseType} to campaign. " +
            $"CampaignId={evt.CampaignId} ResponseId={evt.CampaignResponseId}";

        // Create the lead
        Guid leadId;
        try
        {
            leadId = await _mediator.Send(
                                        new SystemCreateLeadCommand(
                                            TenantId: evt.TenantId,
                                            BusinessUnitId: evt.BusinessUnitId,
                                            Description: description,
                                            Source: "CampaignResponse",
                                            AccountId: accountId,
                                            ContactId: evt.ContactId,
                                            FirstName: contact?.FirstName,
                                            LastName: contact?.LastName,
                                            Email: contact?.Email,
                                            JobTitle: contact?.JobTitle),
                                        ct);

            Console.WriteLine(
                $"[INFO] Lead {leadId} created for contact {evt.ContactId}, response={evt.ResponseType}");
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[ERROR] Failed to create Lead from CampaignResponse {evt.CampaignResponseId}: {ex}");
            throw; // let MassTransit retry / dead-letter
        }

        // Auto-qualify or auto-disqualify based on response type
        if (QualifyingResponses.Contains(evt.ResponseType))
        {
            try
            {
                await _mediator.Send(
                    new SystemQualifyLeadCommand(
                        TenantId: evt.TenantId,
                        BusinessUnitId: evt.BusinessUnitId,
                        LeadId: leadId,
                        AccountId: accountId,
                        // CampaignResponseRecorded has no user attribution (a contact, not a
                        // user, triggered this). Guid.Empty is the system-actor sentinel,
                        // consistent with other system-dispatched commands in this consumer.
                        QualifiedByUserId: Guid.Empty),
                    ct);

                Console.WriteLine($"[INFO] Lead {leadId} auto-qualified (ResponseType={evt.ResponseType})");

                // Full-cycle automation: a qualified nurture lead becomes an Opportunity
                // immediately. AccountId is required by ConvertLeadCommand (the Lead must
                // have an Account before conversion) -- already enforced by
                // SystemQualifyLeadHandler above, so accountId is guaranteed non-null here.
                try
                {
                    var opportunityId = await _mediator.Send(
                        new SystemConvertLeadCommand(
                            TenantId: evt.TenantId,
                            BusinessUnitId: evt.BusinessUnitId,
                            LeadId: leadId,
                            OpportunityTitle: $"{nameLabel} — {evt.ResponseType}"),
                        ct);

                    Console.WriteLine(
                        $"[INFO] Lead {leadId} auto-converted to Opportunity {opportunityId}");
                }
                catch (Exception ex)
                {
                    // Non-fatal -- lead exists and is qualified, just not converted.
                    // Sales team can convert manually from the Leads screen.
                    Console.WriteLine($"[WARN] Auto-convert failed for lead {leadId}: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                // Non-fatal — lead exists, just not qualified
                Console.WriteLine($"[WARN] Auto-qualify failed for lead {leadId}: {ex.Message}");
            }
        }
        else if (DisqualifyingResponses.Contains(evt.ResponseType))
        {
            try
            {
                await _mediator.Send(
                    new SystemDisqualifyLeadCommand(
                        TenantId: evt.TenantId,
                        BusinessUnitId: evt.BusinessUnitId,
                        LeadId: leadId,
                        Reason: $"Auto-disqualified: contact {evt.ResponseType.ToLower()}"),
                    ct);

                Console.WriteLine($"[INFO] Lead {leadId} auto-disqualified (ResponseType={evt.ResponseType})");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Auto-disqualify failed for lead {leadId}: {ex.Message}");
            }
        }
        else
        {
            Console.WriteLine(
                $"[INFO] Lead {leadId} left as New (ResponseType={evt.ResponseType} is neutral)");
        }
    }
}

// ── System-scoped commands ────────────────────────────────────────────────────
public sealed record SystemCreateLeadCommand(
    Guid TenantId, Guid BusinessUnitId,
    string Description, string Source,
    Guid? AccountId = null, Guid? ContactId = null,
    string? FirstName = null, string? LastName = null,
    string? Email = null, string? JobTitle = null) : ISystemCommand<Guid>;

internal sealed class SystemCreateLeadHandler(ILeadRepository leadRepository)
    : IRequestHandler<SystemCreateLeadCommand, Guid>
{
    public async Task<Guid> Handle(SystemCreateLeadCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        if (!Enum.TryParse<LeadSource>(cmd.Source, ignoreCase: true, out var source))
            source = LeadSource.Unknown;

        var accountId = cmd.AccountId.HasValue ? new AccountId(cmd.AccountId.Value) : null;
        var contactId = cmd.ContactId.HasValue ? new ContactId(cmd.ContactId.Value) : null;

        var lead = Lead.Create(tenantId, cmd.BusinessUnitId, cmd.Description, source, accountId, contactId,
            firstName: cmd.FirstName, lastName: cmd.LastName, email: cmd.Email, jobTitle: cmd.JobTitle);
        await leadRepository.AddAsync(lead, ct);
        return lead.Id.Value;
    }
}

public sealed record SystemQualifyLeadCommand(
    Guid TenantId, Guid BusinessUnitId,
    Guid LeadId, Guid? AccountId, Guid QualifiedByUserId) : ISystemCommand<Unit>;

internal sealed class SystemQualifyLeadHandler(ILeadRepository leadRepository)
    : IRequestHandler<SystemQualifyLeadCommand, Unit>
{
    public async Task<Unit> Handle(SystemQualifyLeadCommand cmd, CancellationToken ct)
    {
        var lead = await leadRepository.FindByIdAsync(
            new LeadId(cmd.LeadId), new TenantId(cmd.TenantId), ct);

        if (lead is null) return Unit.Value;

        if (cmd.AccountId is null)
            throw new CrmDomainException(
                $"AccountId is required to qualify Lead '{cmd.LeadId}'.");

        lead.Qualify(cmd.QualifiedByUserId, new AccountId(cmd.AccountId.Value));

        await leadRepository.UpdateAsync(lead, ct);
        return Unit.Value;
    }
}

/// <summary>
/// System-scoped variant of ConvertLeadCommand. Dispatched only by
/// CampaignResponseRecordedConsumer immediately after auto-qualification,
/// completing the full nurture-to-opportunity cycle for inbound campaign
/// responses without requiring a sales rep to manually click Convert.
/// </summary>
public sealed record SystemConvertLeadCommand(
    Guid TenantId, Guid BusinessUnitId,
    Guid LeadId, string OpportunityTitle) : ISystemCommand<Guid>;

internal sealed class SystemConvertLeadHandler(
    ILeadRepository leadRepository,
    IOpportunityRepository opportunityRepository) : IRequestHandler<SystemConvertLeadCommand, Guid>
{
    public async Task<Guid> Handle(SystemConvertLeadCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var leadId = new LeadId(cmd.LeadId);

        var lead = await leadRepository.FindByIdAsync(leadId, tenantId, ct)
            ?? throw new LeadNotFoundException(leadId);

        if (lead.Status != LeadStatus.Qualified)
            throw new CrmDomainException(
                $"Lead '{leadId}' must be Qualified before conversion. Current status: {lead.Status}");

        if (lead.AccountId is null)
            throw new CrmDomainException(
                $"Lead '{leadId}' must have an associated Account to convert to Opportunity.");

        var opportunity = Opportunity.CreateFromLead(
            leadId, tenantId, cmd.BusinessUnitId,
            lead.AccountId, lead.ContactId, cmd.OpportunityTitle);

        lead.ConvertToOpportunity(opportunity.Id.Value, cmd.OpportunityTitle);

        await opportunityRepository.AddAsync(opportunity, ct);
        await leadRepository.UpdateAsync(lead, ct);

        return opportunity.Id.Value;
    }
}

public sealed record SystemDisqualifyLeadCommand(
    Guid TenantId, Guid BusinessUnitId,
    Guid LeadId, string Reason) : ISystemCommand<Unit>;

internal sealed class SystemDisqualifyLeadHandler(ILeadRepository leadRepository)
    : IRequestHandler<SystemDisqualifyLeadCommand, Unit>
{
    public async Task<Unit> Handle(SystemDisqualifyLeadCommand cmd, CancellationToken ct)
    {
        var lead = await leadRepository.FindByIdAsync(
            new LeadId(cmd.LeadId), new TenantId(cmd.TenantId), ct);
        if (lead is null) return Unit.Value;

        lead.Disqualify(cmd.Reason);
        await leadRepository.UpdateAsync(lead, ct);
        return Unit.Value;
    }
}

public sealed record SystemGetContactQuery(
    Guid TenantId, Guid ContactId) : ISystemCommand<ContactResponse?>;

internal sealed class SystemGetContactHandler(IContactRepository contactRepository)
    : IRequestHandler<SystemGetContactQuery, ContactResponse?>
{
    public async Task<ContactResponse?> Handle(SystemGetContactQuery q, CancellationToken ct)
    {
        var contact = await contactRepository.FindByIdAsync(
            new ContactId(q.ContactId), new TenantId(q.TenantId), ct);
        if (contact is null) return null;

        return new ContactResponse(
            contact.Id.Value, contact.AccountId.Value, contact.FullName,
            contact.FirstName, contact.LastName, contact.JobTitle,
            contact.Email?.Value, contact.Phone?.Value,
            contact.IsPrimary, contact.IsActive, contact.CreatedAt);
    }
}

// ── Idempotency check ─────────────────────────────────────────────────────────

/// <summary>
/// Checks whether a Lead already exists carrying the given response marker
/// in its Description (e.g. "ResponseId={guid}"). Used by
/// CampaignResponseRecordedConsumer to make message redelivery safe —
/// without this, an at-least-once outbox redelivery would create duplicate
/// Leads and duplicate Opportunities.
///
/// NOTE: This is a string-match approach using the existing Description
/// field rather than a new schema column, to avoid a migration for a
/// guard-rail concern. If lead volume per tenant grows very large, consider
/// adding an indexed CampaignResponseId column to Leads in a future sprint
/// for query performance — current approach is correct, not necessarily
/// the fastest at scale.
/// </summary>
public sealed record SystemFindLeadByResponseMarkerQuery(
    Guid TenantId, Guid BusinessUnitId, string ResponseMarker) : ISystemCommand<bool>;

internal sealed class SystemFindLeadByResponseMarkerHandler(ILeadRepository leadRepository)
    : IRequestHandler<SystemFindLeadByResponseMarkerQuery, bool>
{
    public async Task<bool> Handle(SystemFindLeadByResponseMarkerQuery q, CancellationToken ct)
    {
        var tenantId = new TenantId(q.TenantId);

        // Confirmed against the real ILeadRepository interface —
        // GetByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, ...)
        var leads = await leadRepository.GetByBusinessUnitAsync(q.BusinessUnitId, tenantId, ct);

        return leads.Any(l => l.Description.Contains(q.ResponseMarker, StringComparison.Ordinal));
    }
}