using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>SLS-19b — tenant-scoped competitor catalog entry.</summary>
public sealed class Competitor : AggregateRoot<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Website { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Competitor() : base(Guid.NewGuid()) { }

    public static Competitor Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        string? website = null,
        string? notes = null)
    {
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        return new Competitor
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name.Trim(),
            Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public void Update(string name, string? website, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        Name = name.Trim();
        Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>SLS-19b — link competitor to an opportunity (strength / outcome).</summary>
public sealed class OpportunityCompetitor : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public OpportunityId OpportunityId { get; private set; } = null!;
    public Guid CompetitorId { get; private set; }
    public CompetitorStrength Strength { get; private set; }
    public CompetitorOutcome Outcome { get; private set; }
    public string? Notes { get; private set; }

    private OpportunityCompetitor() : base(Guid.NewGuid()) { }

    public static OpportunityCompetitor Create(
        TenantId tenantId,
        OpportunityId opportunityId,
        Guid competitorId,
        CompetitorStrength strength = CompetitorStrength.Unknown,
        CompetitorOutcome outcome = CompetitorOutcome.Open,
        string? notes = null)
    {
        if (competitorId == Guid.Empty)
            throw new ArgumentException("CompetitorId is required.", nameof(competitorId));

        return new OpportunityCompetitor
        {
            TenantId = tenantId,
            OpportunityId = opportunityId,
            CompetitorId = competitorId,
            Strength = strength,
            Outcome = outcome,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public void Update(CompetitorStrength strength, CompetitorOutcome outcome, string? notes)
    {
        Strength = strength;
        Outcome = outcome;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}

public enum CompetitorStrength
{
    Unknown = 0,
    Weak = 1,
    Moderate = 2,
    Strong = 3
}

public enum CompetitorOutcome
{
    Open = 0,
    WonAgainst = 1,
    LostTo = 2
}
