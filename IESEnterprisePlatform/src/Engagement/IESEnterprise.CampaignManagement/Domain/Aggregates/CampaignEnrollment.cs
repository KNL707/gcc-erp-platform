using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

/// <summary>
/// Tracks a single contact's position and progress through a WorkflowCampaign.
/// Exists only for WorkflowCampaign — SingleSendCampaign has no enrollment concept.
///
/// State machine: Enrolled → InProgress → Completed | Exited
///
/// Invariants:
/// - ContactId and WorkflowCampaignId are required and immutable.
/// - CurrentStepId is null when first Enrolled (contact has not started executing yet).
/// - A contact can only be Enrolled, InProgress, or in a terminal state.
/// - Once Completed or Exited, no further state changes are permitted.
/// - Step advancement validates the provided StepId against the campaign graph
///   in the Application layer (not here — the aggregate does not load the graph).
/// </summary>
public sealed class CampaignEnrollment : AggregateRoot<CampaignEnrollmentId>
{
    public TenantId            TenantId           { get; private set; } = null!;
    public Guid                BusinessUnitId     { get; private set; }
    public WorkflowCampaignId  WorkflowCampaignId { get; private set; } = null!;
    public Guid                ContactId          { get; private set; }
    public EnrollmentStatus    Status             { get; private set; }

    /// <summary>The step the contact is currently executing. Null until the first AdvanceStep.</summary>
    public StepId?             CurrentStepId      { get; private set; }

    public DateTimeOffset      EnrolledAt         { get; private set; }
    public DateTimeOffset      LastModifiedAt     { get; private set; }
    public DateTimeOffset?     CompletedAt        { get; private set; }

    // EF Core constructor
    private CampaignEnrollment() : base(new CampaignEnrollmentId(Guid.NewGuid())) { }

    private CampaignEnrollment(
        CampaignEnrollmentId id,
        TenantId             tenantId,
        Guid                 businessUnitId,
        WorkflowCampaignId   workflowCampaignId,
        Guid                 contactId) : base(id)
    {
        TenantId           = tenantId;
        BusinessUnitId     = businessUnitId;
        WorkflowCampaignId = workflowCampaignId;
        ContactId          = contactId;
        Status             = EnrollmentStatus.Enrolled;
        EnrolledAt         = DateTimeOffset.UtcNow;
        LastModifiedAt     = DateTimeOffset.UtcNow;
    }

    public static CampaignEnrollment Create(
        TenantId           tenantId,
        Guid               businessUnitId,
        WorkflowCampaignId workflowCampaignId,
        Guid               contactId)
    {
        if (businessUnitId == Guid.Empty)
            throw new CampaignDomainException("BusinessUnitId is required for an enrollment.");

        if (contactId == Guid.Empty)
            throw new CampaignDomainException("ContactId is required for an enrollment.");

        if (workflowCampaignId is null || workflowCampaignId.Value == Guid.Empty)
            throw new CampaignDomainException("WorkflowCampaignId is required for an enrollment.");

        var enrollment = new CampaignEnrollment(
            CampaignEnrollmentId.New(), tenantId, businessUnitId,
            workflowCampaignId, contactId);

        enrollment.RaiseDomainEvent(new CampaignEnrollmentCreated(
            enrollment.Id.Value, tenantId.Value,
            workflowCampaignId.Value, contactId,
            DateTimeOffset.UtcNow));

        return enrollment;
    }

    // ── State Transitions ─────────────────────────────────────────────────────

    /// <summary>
    /// Advances the contact to the next step in the workflow graph.
    /// The Application layer is responsible for determining the correct next StepId
    /// by evaluating the transition conditions against the campaign's step graph.
    /// </summary>
    public void AdvanceStep(StepId nextStepId)
    {
        GuardNotTerminal("advance step for");

        var previousStepId = CurrentStepId;

        CurrentStepId  = nextStepId;
        Status         = EnrollmentStatus.InProgress;
        LastModifiedAt = DateTimeOffset.UtcNow;

        if (previousStepId is not null)
        {
            RaiseDomainEvent(new EnrollmentStepAdvanced(
                Id.Value, TenantId.Value,
                previousStepId.Value, nextStepId.Value,
                DateTimeOffset.UtcNow));
        }
    }

    public void Complete()
    {
        GuardNotTerminal("complete");

        Status         = EnrollmentStatus.Completed;
        CompletedAt    = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new EnrollmentCompleted(
            Id.Value, TenantId.Value, ContactId, DateTimeOffset.UtcNow));
    }

    public void Exit(string reason)
    {
        GuardNotTerminal("exit");

        if (string.IsNullOrWhiteSpace(reason))
            throw new CampaignDomainException("A reason is required when exiting an enrollment.");

        Status         = EnrollmentStatus.Exited;
        CompletedAt    = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new EnrollmentExited(
            Id.Value, TenantId.Value, ContactId, reason, DateTimeOffset.UtcNow));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    public bool IsTerminal() =>
        Status is EnrollmentStatus.Completed or EnrollmentStatus.Exited;

    private void GuardNotTerminal(string operation)
    {
        if (IsTerminal())
            throw new CampaignDomainException(
                $"Cannot {operation} an enrollment that is already in terminal state '{Status}'.");
    }
}
