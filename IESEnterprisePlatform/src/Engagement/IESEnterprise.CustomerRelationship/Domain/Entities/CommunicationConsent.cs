using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Entities;

/// <summary>
/// CM-8 — system-of-record consent ledger (CRM).
/// Campaign send does not read this table cross-context at runtime (ADR-004);
/// email OptedOut dual-writes EmailSuppression; WhatsApp uses Contact/Lead WhatsAppOptIn
/// snapshotted onto segment members. Customer reads via query — never stores a second copy.
/// </summary>
public enum ConsentChannel
{
    Email = 0,
    WhatsApp = 1,
    Sms = 2,
    Voice = 3
}

public enum ConsentStatus
{
    Unknown = 0,
    OptedIn = 1,
    OptedOut = 2
}

public enum ConsentLegalBasis
{
    Consent = 0,
    LegitimateInterest = 1,
    Contract = 2,
    LegalObligation = 3,
    Other = 4
}

public enum ConsentSubjectType
{
    Account = 0,
    Contact = 1,
    Lead = 2,
    AddressOnly = 3
}

public sealed class CommunicationConsent : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public ConsentSubjectType SubjectType { get; private set; }
    public Guid? SubjectId { get; private set; }
    public ConsentChannel Channel { get; private set; }
    public ConsentStatus Status { get; private set; }
    public ConsentLegalBasis LegalBasis { get; private set; }
    public string ChannelAddressNormalized { get; private set; } = null!;
    public string? Source { get; private set; }
    public Guid? CapturedByUserId { get; private set; }
    public DateTimeOffset CapturedAt { get; private set; }
    public string? Notes { get; private set; }

    private CommunicationConsent() : base(Guid.NewGuid()) { }

    public static CommunicationConsent Record(
        TenantId tenantId,
        ConsentSubjectType subjectType,
        Guid? subjectId,
        ConsentChannel channel,
        ConsentStatus status,
        string channelAddress,
        ConsentLegalBasis legalBasis = ConsentLegalBasis.Consent,
        string? source = null,
        Guid? capturedByUserId = null,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(channelAddress))
            throw new ArgumentException("Channel address is required.", nameof(channelAddress));
        if (subjectType != ConsentSubjectType.AddressOnly
            && (subjectId is null || subjectId == Guid.Empty))
            throw new ArgumentException("SubjectId is required for Account/Contact/Lead subjects.");

        return new CommunicationConsent
        {
            TenantId = tenantId,
            SubjectType = subjectType,
            SubjectId = subjectType == ConsentSubjectType.AddressOnly ? null : subjectId,
            Channel = channel,
            Status = status,
            LegalBasis = legalBasis,
            ChannelAddressNormalized = NormalizeAddress(channel, channelAddress),
            Source = string.IsNullOrWhiteSpace(source) ? null : source.Trim(),
            CapturedByUserId = capturedByUserId is { } u && u != Guid.Empty ? u : null,
            CapturedAt = DateTimeOffset.UtcNow,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public static string NormalizeAddress(ConsentChannel channel, string address)
    {
        var t = address.Trim();
        return channel == ConsentChannel.Email ? t.ToLowerInvariant() : t;
    }

    public bool BlocksOutbound => Status == ConsentStatus.OptedOut;
}
