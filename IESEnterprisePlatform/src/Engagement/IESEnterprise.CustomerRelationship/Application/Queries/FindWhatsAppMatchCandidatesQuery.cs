using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

/// <summary>
/// WA-3 — supports the WhatsApp webhook receiver's inbound-message matching
/// (option "a": exact-match a customer's WhatsApp number against Contact/Lead
/// before falling back to a review queue). Returns EVERY match across both
/// aggregate types — the caller decides what "exactly one" vs "zero or many"
/// means for its own purposes; this query doesn't pick a winner itself.
///
/// UNCONFIRMED — flagging explicitly rather than silently assuming: this
/// handler's DbContext access (db.Contacts / db.Leads) and its
/// IRequestHandler/IQueryHandler base type are inferred from this
/// conversation's extensive but indirect exposure to this codebase's CRM
/// query conventions (GetLeadDetailQueryHandler, ListContactsForPickerQueryHandler,
/// etc., referenced in planning docs and stack traces) — NOT verified
/// against a real CrmQueries.cs or CrmDbContext file, unlike every other
/// change made earlier in this session. This is new, additive code with no
/// existing callers to break, which is why it's being written despite that —
/// but confirm it compiles against the real CrmDbContext/handler base before
/// trusting it blindly, the same discipline applied everywhere else this
/// session.
/// </summary>
[Permission("Contact:Read")]
public sealed record FindWhatsAppMatchCandidatesQuery(Guid TenantId, string WhatsAppNumber)
    : IQuery<IReadOnlyList<WhatsAppMatchCandidate>>;

public sealed record WhatsAppMatchCandidate(
    string EntityType,      // "Contact" or "Lead" — matches RelatedEntityType's string values
    Guid EntityId,
    Guid BusinessUnitId,    // needed so the caller can create an Activity without a second lookup
    string DisplayName);

internal sealed class FindWhatsAppMatchCandidatesHandler(CrmDbContext db)
    : IRequestHandler<FindWhatsAppMatchCandidatesQuery, IReadOnlyList<WhatsAppMatchCandidate>>
{
    public async Task<IReadOnlyList<WhatsAppMatchCandidate>> Handle(
        FindWhatsAppMatchCandidatesQuery query, CancellationToken ct)
    {
        // EF.Property<Guid>() for TenantId/Id per rule 5.11/5.22 — VO record
        // equality does not reliably translate to SQL in this codebase.
        var contactMatches = await db.Contacts
            .Where(c => c.WhatsAppNumber == query.WhatsAppNumber
                     && EF.Property<Guid>(c, "TenantId") == query.TenantId)
            .Select(c => new WhatsAppMatchCandidate(
                "Contact", EF.Property<Guid>(c, "Id"), c.BusinessUnitId, c.FullName))
            .ToListAsync(ct);

        var leadMatches = await db.Leads
            .Where(l => l.WhatsAppNumber == query.WhatsAppNumber
                     && EF.Property<Guid>(l, "TenantId") == query.TenantId)
            .Select(l => new WhatsAppMatchCandidate(
                "Lead", EF.Property<Guid>(l, "Id"), l.BusinessUnitId,
                (l.FirstName ?? "") + " " + (l.LastName ?? "")))
            .ToListAsync(ct);

        return contactMatches.Concat(leadMatches).ToList();
    }
}