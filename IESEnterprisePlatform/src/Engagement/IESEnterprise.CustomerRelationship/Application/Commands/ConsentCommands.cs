using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

/// <summary>CM-8 — append a consent ledger row (latest row wins for queries).</summary>
[Permission("Consent:Manage")]
public sealed record RecordCommunicationConsentCommand(
    Guid TenantId,
    ConsentSubjectType SubjectType,
    Guid? SubjectId,
    ConsentChannel Channel,
    ConsentStatus Status,
    string ChannelAddress,
    ConsentLegalBasis LegalBasis = ConsentLegalBasis.Consent,
    string? Source = null,
    Guid? ActorUserId = null,
    string? Notes = null) : IRequest<Guid>;

internal sealed class RecordCommunicationConsentHandler(CrmDbContext db)
    : IRequestHandler<RecordCommunicationConsentCommand, Guid>
{
    public async Task<Guid> Handle(RecordCommunicationConsentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var row = CommunicationConsent.Record(
            tenantId,
            command.SubjectType,
            command.SubjectId,
            command.Channel,
            command.Status,
            command.ChannelAddress,
            command.LegalBasis,
            command.Source,
            command.ActorUserId,
            command.Notes);

        await db.CommunicationConsents.AddAsync(row, ct);

        if (command.Channel == ConsentChannel.WhatsApp
            && command.SubjectType == ConsentSubjectType.Contact
            && command.SubjectId is { } sid && sid != Guid.Empty)
        {
            var contact = await db.Contacts.FirstOrDefaultAsync(
                c => c.Id == new ContactId(sid), ct);
            if (contact is not null
                && EF.Property<TenantId>(contact, "TenantId") == tenantId)
            {
                contact.SetWhatsAppPreferences(
                    contact.WhatsAppNumber,
                    optIn: command.Status == ConsentStatus.OptedIn);
            }
        }

        await db.SaveChangesAsync(ct);
        return row.Id;
    }
}
