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
using Microsoft.Extensions.Logging;
using AccountId = IESEnterprise.CustomerRelationship.Domain.ValueObjects.AccountId;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

/// <summary>
/// Handles CampaignResponseRecorded cross-context event.
/// Creates a CRM Lead from the responding contact and leaves it at New/initial
/// status for a sales rep to review, complete, and qualify manually.
///
/// This consumer previously auto-qualified (and, at one point, even
/// auto-converted to an Opportunity) based on ResponseType alone. Both of
/// those steps have been removed by design — a campaign response only tells
/// us the contact clicked/replied, not that the lead is sales-ready, and
/// skipping the review step meant qualified/converted leads could carry
/// incomplete or wrong information the rep never had a chance to correct.
///
/// Logging: uses ILogger (structured, severity-aware, flows to the Aspire
/// dashboard / OpenTelemetry). IDs only — no names, emails or phone numbers
/// are ever written to logs. Exceptions are NOT caught-and-rethrown here for
/// logging purposes: MassTransit already logs the fault and applies its
/// retry / dead-letter policy, so logging as well would double-report every
/// failure.
/// </summary>
public sealed class CampaignResponseRecordedConsumer(
    IMediator mediator,
    ILogger<CampaignResponseRecordedConsumer> logger) : IConsumer<CampaignResponseRecorded>
{
    public async Task Consume(ConsumeContext<CampaignResponseRecorded> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["TenantId"] = evt.TenantId,
            ["CampaignResponseId"] = evt.CampaignResponseId
        });

        // ── Idempotency guard ────────────────────────────────────────────────
        // Outbox delivery is at-least-once (CampaignOutboxPublisher retries on
        // failure). Without this check, a redelivered CampaignResponseRecorded
        // would create a SECOND Lead for the same response — a real
        // data-integrity/duplication risk, not cosmetic.
        //
        // CampaignResponseId is a real, indexed column on Lead (see Lead.cs) —
        // an indexed lookup, not the old Description.Contains("ResponseId=...")
        // string-scan this consumer used before that column existed.
        //
        // If the check itself throws, the exception propagates (deliberately —
        // do NOT swallow it and proceed to create a possible duplicate) and
        // MassTransit retries the whole message.
        //
        // Known transition-period caveat: Leads created before this column was
        // added only carry the old "[sys:...ResponseId=...]" marker in
        // Description with CampaignResponseId left NULL. If one of THOSE
        // specific responses is ever redelivered post-migration, this check
        // won't find it and would create a duplicate Lead for that one old
        // response. Not solved here — would need a one-time backfill of
        // CampaignResponseId from the old Description marker for pre-existing
        // rows if that risk needs closing.
        //
        // Note: check-then-create is not atomic. Two concurrent redeliveries can
        // both pass this guard; a filtered unique index on Lead.CampaignResponseId
        // (WHERE CampaignResponseId IS NOT NULL) is the real backstop.
        var existing = await mediator.Send(
            new SystemFindLeadByCampaignResponseIdQuery(evt.TenantId, evt.CampaignResponseId), ct);

        if (existing is not null)
        {
            logger.LogInformation(
                "Duplicate delivery skipped; Lead {LeadId} already exists for this CampaignResponse",
                existing);
            return;
        }

        // Resolve contact to get AccountId and display name.
        // Failure here is tolerated (Lead is still created, just without contact
        // details) but is logged as a warning WITH the exception because it
        // produces a silently degraded Lead.
        Guid? accountId = null;
        string contactName = string.Empty;
        ContactResponse? contact = null;
        try
        {
            contact = await mediator.Send(
                new SystemGetContactQuery(evt.TenantId, evt.ContactId), ct);
            accountId = contact?.AccountId;
            contactName = contact is not null
                ? $"{contact.FirstName} {contact.LastName}".Trim()
                : string.Empty;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Contact {ContactId} lookup failed; creating Lead without contact details",
                evt.ContactId);
        }

        // Build a human-readable description.
        // The " responded {type} to campaign" sentence is load-bearing — do not
        // remove or reorder it: LeadsPipeline.razor's ToItem() parses this exact
        // pattern out of Description to populate the grid's Contact/Response
        // columns for campaign-sourced leads. Notes is appended after it, not
        // used as a replacement, so that parsing keeps working.
        //
        // CampaignName may be null if the caller didn't supply one — falls
        // back to generic wording. CampaignId/ResponseId are intentionally
        // NOT embedded anywhere in this string (previous versions of this
        // consumer smuggled ResponseId into a hidden "[sys:...]" trailer here
        // purely so the idempotency check could string-match it — that's no
        // longer needed now that CampaignResponseId is a real, indexed column
        // on Lead, set directly via SystemCreateLeadCommand below. Description
        // is now purely human-readable, nothing hidden in it.
        var nameLabel = string.IsNullOrWhiteSpace(contactName) ? "Unknown contact" : contactName;
        var campaignLabel = string.IsNullOrWhiteSpace(evt.CampaignName)
            ? "campaign"                                  // graceful fallback — CampaignName
                                                          // not yet threaded through from the
                                                          // client on every caller
            : $"campaign \"{evt.CampaignName.Trim()}\"";
        var description =
            $"{nameLabel} responded {evt.ResponseType} to {campaignLabel}.";

        if (!string.IsNullOrWhiteSpace(evt.Notes))
            description += $" Notes: {evt.Notes.Trim()}";

        // Create the lead. Exceptions propagate to MassTransit (retry / dead-letter).
        var leadId = await mediator.Send(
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
                JobTitle: contact?.JobTitle,
                CampaignResponseId: evt.CampaignResponseId),
            ct);

        // Leads created from a campaign response are intentionally left at
        // New/initial status, regardless of ResponseType. They previously
        // auto-qualified (and, before that fix, even auto-converted to an
        // Opportunity) based on ResponseType alone -- that's been removed.
        // A campaign response only tells us the contact clicked/replied; it
        // does not tell us the lead is actually sales-ready, and auto-
        // qualifying skipped the step where a rep reviews/fills in the
        // lead's captured details before deciding to qualify it themselves
        // from the Leads screen (QualifyLeadCommand).
        logger.LogInformation(
            "Lead {LeadId} created as New for Contact {ContactId} (ResponseType={ResponseType}); left for manual review/qualification",
            leadId, evt.ContactId, evt.ResponseType);
    }
}

// ── System-scoped commands ────────────────────────────────────────────────────
public sealed record SystemCreateLeadCommand(
    Guid TenantId, Guid BusinessUnitId,
    string Description, string Source,
    Guid? AccountId = null, Guid? ContactId = null,
    string? FirstName = null, string? LastName = null,
    string? Email = null, string? JobTitle = null,
    Guid? CampaignResponseId = null) : ISystemCommand<Guid>;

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
            firstName: cmd.FirstName, lastName: cmd.LastName, email: cmd.Email, jobTitle: cmd.JobTitle,
            campaignResponseId: cmd.CampaignResponseId);
        await leadRepository.AddAsync(lead, ct);
        return lead.Id.Value;
    }
}

// NOTE: SystemQualifyLead / SystemConvertLead / SystemDisqualifyLead below are no
// longer dispatched by CampaignResponseRecordedConsumer (auto-qualify/convert was
// removed by design). They are left untouched here because other callers have not
// been ruled out — grep for usages and delete if none remain.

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
/// System-scoped variant of ConvertLeadCommand. Formerly dispatched by
/// CampaignResponseRecordedConsumer immediately after auto-qualification;
/// that flow has been removed (see consumer summary). Retained pending a
/// check for other callers.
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
/// Checks whether a Lead already exists for the given CampaignResponseId, via
/// the real, indexed CampaignResponseId column on Lead (ILeadRepository.
/// FindByCampaignResponseIdAsync). Used by CampaignResponseRecordedConsumer
/// to make message redelivery safe — without this, an at-least-once outbox
/// redelivery would create duplicate Leads and duplicate Opportunities.
///
/// Supersedes the earlier SystemFindLeadByResponseMarkerQuery, which did a
/// full-table Description.Contains("ResponseId=...") string scan across every
/// Lead in the business unit — correct, but not the fastest at scale, and
/// exactly the "if lead volume grows very large, add an indexed column"
/// upgrade that query's own doc comment already called out as future work.
/// Returns the matching Lead's Id (Guid?) so the caller can log which Lead it
/// collided with, rather than a plain bool.
/// </summary>
public sealed record SystemFindLeadByCampaignResponseIdQuery(
    Guid TenantId, Guid CampaignResponseId) : ISystemCommand<Guid?>;

internal sealed class SystemFindLeadByCampaignResponseIdHandler(ILeadRepository leadRepository)
    : IRequestHandler<SystemFindLeadByCampaignResponseIdQuery, Guid?>
{
    public async Task<Guid?> Handle(SystemFindLeadByCampaignResponseIdQuery q, CancellationToken ct)
    {
        var lead = await leadRepository.FindByCampaignResponseIdAsync(
            q.CampaignResponseId, new TenantId(q.TenantId), ct);

        return lead?.Id.Value;
    }
}