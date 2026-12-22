using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

public sealed record ConsentStatusDto(
    ConsentChannel Channel,
    ConsentStatus Status,
    string ChannelAddressNormalized,
    ConsentLegalBasis LegalBasis,
    DateTimeOffset CapturedAt,
    string? Source,
    Guid? SubjectId,
    ConsentSubjectType SubjectType);

[Permission("Consent:Read")]
public sealed record GetLatestConsentByAddressQuery(
    Guid TenantId,
    ConsentChannel Channel,
    string ChannelAddress) : IRequest<ConsentStatusDto?>;

internal sealed class GetLatestConsentByAddressHandler(CrmDbContext db)
    : IRequestHandler<GetLatestConsentByAddressQuery, ConsentStatusDto?>
{
    public async Task<ConsentStatusDto?> Handle(
        GetLatestConsentByAddressQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var norm = CommunicationConsent.NormalizeAddress(query.Channel, query.ChannelAddress);
        var row = await db.CommunicationConsents.AsNoTracking()
            .Where(c => EF.Property<TenantId>(c, "TenantId") == tenantId
                     && c.Channel == query.Channel
                     && c.ChannelAddressNormalized == norm)
            .OrderByDescending(c => c.CapturedAt)
            .FirstOrDefaultAsync(ct);
        return row is null ? null : ToDto(row);
    }

    internal static ConsentStatusDto ToDto(CommunicationConsent c) => new(
        c.Channel, c.Status, c.ChannelAddressNormalized, c.LegalBasis,
        c.CapturedAt, c.Source, c.SubjectId, c.SubjectType);
}

[Permission("Consent:Read")]
public sealed record CanSendToChannelQuery(
    Guid TenantId,
    ConsentChannel Channel,
    string ChannelAddress) : IRequest<bool>;

internal sealed class CanSendToChannelHandler(CrmDbContext db)
    : IRequestHandler<CanSendToChannelQuery, bool>
{
    public async Task<bool> Handle(CanSendToChannelQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var norm = CommunicationConsent.NormalizeAddress(query.Channel, query.ChannelAddress);
        var latest = await db.CommunicationConsents.AsNoTracking()
            .Where(c => EF.Property<TenantId>(c, "TenantId") == tenantId
                     && c.Channel == query.Channel
                     && c.ChannelAddressNormalized == norm)
            .OrderByDescending(c => c.CapturedAt)
            .Select(c => (ConsentStatus?)c.Status)
            .FirstOrDefaultAsync(ct);

        // No row → allow (Unknown). OptedOut blocks.
        return latest != ConsentStatus.OptedOut;
    }
}

[Permission("Consent:Read")]
public sealed record ListConsentsForSubjectQuery(
    Guid TenantId,
    ConsentSubjectType SubjectType,
    Guid SubjectId) : IRequest<IReadOnlyList<ConsentStatusDto>>;

internal sealed class ListConsentsForSubjectHandler(CrmDbContext db)
    : IRequestHandler<ListConsentsForSubjectQuery, IReadOnlyList<ConsentStatusDto>>
{
    public async Task<IReadOnlyList<ConsentStatusDto>> Handle(
        ListConsentsForSubjectQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var rows = await db.CommunicationConsents.AsNoTracking()
            .Where(c => EF.Property<TenantId>(c, "TenantId") == tenantId
                     && c.SubjectType == query.SubjectType
                     && c.SubjectId == query.SubjectId)
            .OrderByDescending(c => c.CapturedAt)
            .Take(100)
            .ToListAsync(ct);
        return rows.Select(GetLatestConsentByAddressHandler.ToDto).ToList();
    }
}
