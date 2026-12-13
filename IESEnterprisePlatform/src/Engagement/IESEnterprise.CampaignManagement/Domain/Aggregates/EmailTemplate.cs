using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

public sealed record EmailTemplateId(Guid Value)
{
    public static EmailTemplateId New() => new(Guid.NewGuid());
}

public sealed class EmailTemplate : AggregateRoot<EmailTemplateId>
{
    private EmailTemplate() : base(new EmailTemplateId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Subject { get; private set; } = null!;
    public string HtmlBody { get; private set; } = null!;
    public string? PlainTextFallback { get; private set; }
    public bool IsArchived { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>User | AiAgent | System — null means pre-provenance.</summary>
    public string? ChangeOrigin { get; private set; }

    /// <summary>Chat pending-action id or workflow step id.</summary>
    public Guid? AiCorrelationId { get; private set; }

    /// <summary>Applies AI/system provenance. No-op for null or User origin.</summary>
    public void ApplyProvenance(IESEnterprise.Platform.SharedKernel.Provenance.WriteProvenance? provenance)
    {
        if (provenance is null) return;
        if (provenance.Origin == IESEnterprise.Platform.SharedKernel.Provenance.ChangeOrigin.User)
            return;

        ChangeOrigin = provenance.Origin;
        if (provenance.CorrelationId is Guid cid)
            AiCorrelationId = cid;
    }

    public static EmailTemplate Create(
        TenantId tenantId, Guid businessUnitId,
        string name, string subject, string htmlBody, string? plainTextFallback = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Template name is required.");
        if (string.IsNullOrWhiteSpace(subject))
            throw new CampaignDomainException("Subject is required.");
        if (string.IsNullOrWhiteSpace(htmlBody))
            throw new CampaignDomainException("Template body cannot be empty.");

        var template = new EmailTemplate
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name,
            Subject = subject,
            HtmlBody = htmlBody,
            PlainTextFallback = plainTextFallback,
            IsArchived = false,
            CreatedAt = DateTimeOffset.UtcNow
        };

        template.RaiseDomainEvent(new EmailTemplateCreated(
            template.Id.Value, tenantId.Value, businessUnitId, name, DateTimeOffset.UtcNow));

        return template;
    }

    public void Update(string name, string subject, string htmlBody, string? plainTextFallback)
    {
        if (string.IsNullOrWhiteSpace(subject))
            throw new CampaignDomainException("Subject is required.");
        if (string.IsNullOrWhiteSpace(htmlBody))
            throw new CampaignDomainException("Template body cannot be empty.");

        Name = name;
        Subject = subject;
        HtmlBody = htmlBody;
        PlainTextFallback = plainTextFallback;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Archive()
    {
        if (IsArchived)
            throw new CampaignDomainException($"Template '{Id}' is already archived.");
        IsArchived = true;
        RaiseDomainEvent(new EmailTemplateArchived(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void Unarchive()
    {
        if (!IsArchived)
            throw new CampaignDomainException($"Template '{Id}' is not archived.");
        IsArchived = false;
    }
}
