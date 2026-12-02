using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.Exceptions;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.AiOrchestration.Tests;

/// <summary>P1-02: separation of duties and approval invariants on <see cref="AiWorkflowRun"/>.</summary>
public sealed class AiWorkflowRunApprovalTests
{
    private static AiWorkflowRun NewDraftWithStep(Guid requester)
    {
        var run = AiWorkflowRun.CreateDraft(
            new TenantId(Guid.NewGuid()), Guid.NewGuid(), requester, "Create a lead for Acme", requesterBearerToken: null);
        run.AddStep(1, "crm_create_lead", "{}", "because the goal asks for it");
        return run;
    }

    [Fact]
    public void Approve_by_the_requester_is_rejected()
    {
        var requester = Guid.NewGuid();
        var run = NewDraftWithStep(requester);

        Assert.Throws<AiOrchestrationDomainException>(() => run.Approve(requester));
        Assert.Equal(AiWorkflowRunStatus.Draft, run.Status);
        Assert.Null(run.ApprovedByUserId);
    }

    [Fact]
    public void Approve_by_a_different_person_succeeds_and_records_both_identities()
    {
        var requester = Guid.NewGuid();
        var approver = Guid.NewGuid();
        var run = NewDraftWithStep(requester);

        run.Approve(approver);

        Assert.Equal(AiWorkflowRunStatus.Approved, run.Status);
        Assert.Equal(requester, run.RequestedByUserId);
        Assert.Equal(approver, run.ApprovedByUserId);
    }

    [Fact]
    public void Approve_with_an_empty_approver_is_rejected()
    {
        var run = NewDraftWithStep(Guid.NewGuid());

        Assert.Throws<AiOrchestrationDomainException>(() => run.Approve(Guid.Empty));
    }

    [Fact]
    public void Approve_without_steps_is_rejected()
    {
        var run = AiWorkflowRun.CreateDraft(
            new TenantId(Guid.NewGuid()), Guid.NewGuid(), Guid.NewGuid(), "Goal", requesterBearerToken: null);

        Assert.Throws<AiOrchestrationDomainException>(() => run.Approve(Guid.NewGuid()));
    }

    [Fact]
    public void A_run_cannot_start_executing_before_it_is_approved()
    {
        var run = NewDraftWithStep(Guid.NewGuid());

        Assert.Throws<AiOrchestrationDomainException>(() => run.MarkExecuting());
    }

    [Fact]
    public void A_run_that_was_refused_approval_cannot_be_executed_by_retrying_as_the_requester()
    {
        var requester = Guid.NewGuid();
        var run = NewDraftWithStep(requester);

        Assert.Throws<AiOrchestrationDomainException>(() => run.Approve(requester));
        Assert.Throws<AiOrchestrationDomainException>(() => run.MarkExecuting());
    }
}
