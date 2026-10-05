using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-6 — forecast submission aggregate root (Draft | Submitted | Reopened).
/// Lines are separate aggregates/rows linked by SubmissionId (rule 5.35).
/// </summary>
public sealed class ForecastSubmission
{
    public ForecastSubmissionId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public Guid PeriodId { get; private set; }
    public Guid SubmittedByUserId { get; private set; }
    public ForecastSubmissionStatus Status { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Data-quality: open entries with null ExpectedCloseDate (FC-2 field).</summary>
    public int NoCloseDateCount { get; private set; }

    private ForecastSubmission() { }

    public static ForecastSubmission CreateDraft(
        TenantId tenantId,
        Guid businessUnitId,
        Guid periodId,
        Guid submittedByUserId)
    {
        if (businessUnitId == Guid.Empty)
            throw new SalesDomainException("BusinessUnitId is required.");
        if (periodId == Guid.Empty)
            throw new SalesDomainException("PeriodId is required.");
        if (submittedByUserId == Guid.Empty)
            throw new SalesDomainException("SubmittedByUserId is required.");

        return new ForecastSubmission
        {
            Id = ForecastSubmissionId.New(),
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            PeriodId = periodId,
            SubmittedByUserId = submittedByUserId,
            Status = ForecastSubmissionStatus.Draft,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
    }

    public void MarkSubmitted(int noCloseDateCount)
    {
        if (Status == ForecastSubmissionStatus.Submitted)
            throw new SalesDomainException("Submission is already submitted.");

        Status = ForecastSubmissionStatus.Submitted;
        SubmittedAt = DateTimeOffset.UtcNow;
        NoCloseDateCount = noCloseDateCount;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Reopen()
    {
        if (Status != ForecastSubmissionStatus.Submitted)
            throw new SalesDomainException("Only a submitted forecast can be reopened.");

        Status = ForecastSubmissionStatus.Reopened;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void EnsureEditable()
    {
        if (Status == ForecastSubmissionStatus.Submitted)
            throw new SalesDomainException("Submitted forecast is read-only. Reopen before editing, or use manager override.");
    }
}
