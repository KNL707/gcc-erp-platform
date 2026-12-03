using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.DomainEvents;
using IESEnterprise.AiOrchestration.Domain.Exceptions;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.AiOrchestration.Tests;

/// <summary>P3-01: every legal and illegal transition of <see cref="AiWorkflowRun"/>.</summary>
public sealed class AiWorkflowRunStateMachineTests
{
    private static readonly Guid Requester = Guid.NewGuid();
    private static readonly Guid Approver = Guid.NewGuid();

    private static AiWorkflowRun Draft(string? token = "tok") =>
        AiWorkflowRun.CreateDraft(new TenantId(Guid.NewGuid()), Guid.NewGuid(), Requester, "Do the thing", token);

    private static AiWorkflowRun DraftWithStep()
    {
        var run = Draft();
        run.AddStep(1, "crm_list_leads", "{}", "why");
        return run;
    }

    private static AiWorkflowRun Approved() { var r = DraftWithStep(); r.Approve(Approver); return r; }
    private static AiWorkflowRun Executing() { var r = Approved(); r.MarkExecuting(); return r; }

    // ── creation ──────────────────────────────────────────────────────────
    [Fact]
    public void New_run_is_draft_and_keeps_the_requester_and_token()
    {
        var run = Draft("secret");
        Assert.Equal(AiWorkflowRunStatus.Draft, run.Status);
        Assert.Equal(Requester, run.RequestedByUserId);
        Assert.Equal("secret", run.RequesterBearerToken);
        Assert.Empty(run.DomainEvents);   // nothing auditable until a human acts
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Goal_is_required(string goal) =>
        Assert.Throws<AiOrchestrationDomainException>(() =>
            AiWorkflowRun.CreateDraft(new TenantId(Guid.NewGuid()), Guid.NewGuid(), Requester, goal, null));

    [Fact]
    public void Goal_is_trimmed() =>
        Assert.Equal("Hello", AiWorkflowRun.CreateDraft(new TenantId(Guid.NewGuid()), Guid.NewGuid(), Requester, "  Hello  ", null).Goal);

    // ── steps ─────────────────────────────────────────────────────────────
    [Fact]
    public void Step_starts_pending_with_trimmed_tool_name()
    {
        var step = Draft().AddStep(1, "  crm_list_leads ", "{}", "  reason ");
        Assert.Equal(AiWorkflowStepStatus.Pending, step.Status);
        Assert.Equal("crm_list_leads", step.ToolName);
        Assert.Equal("reason", step.Rationale);
    }

    [Fact]
    public void Step_requires_a_tool_name() =>
        Assert.Throws<AiOrchestrationDomainException>(() => Draft().AddStep(1, " ", "{}", "r"));

    [Fact]
    public void Steps_cannot_be_added_after_approval() =>
        Assert.Throws<AiOrchestrationDomainException>(() => Approved().AddStep(2, "crm_list_leads", "{}", "r"));

    [Fact]
    public void Dropped_step_warnings_are_recorded_only_while_draft()
    {
        var run = DraftWithStep();
        run.RecordDroppedStepWarning("dropped sales_create_quote");
        Assert.Single(run.DroppedStepWarnings);

        run.Approve(Approver);
        Assert.Throws<AiOrchestrationDomainException>(() => run.RecordDroppedStepWarning("late"));
    }

    [Fact]
    public void Step_transitions_record_result_or_error()
    {
        var step = Draft().AddStep(1, "t", "{}", "r");
        step.MarkSucceeded("{\"ok\":true}");
        Assert.Equal(AiWorkflowStepStatus.Succeeded, step.Status);
        Assert.Equal("{\"ok\":true}", step.ResultJson);

        var failing = Draft().AddStep(1, "t", "{}", "r");
        failing.MarkFailed("boom");
        Assert.Equal(AiWorkflowStepStatus.Failed, failing.Status);
        Assert.Equal("boom", failing.ErrorMessage);

        var skipped = Draft().AddStep(1, "t", "{}", "r");
        skipped.MarkSkipped();
        Assert.Equal(AiWorkflowStepStatus.Skipped, skipped.Status);
    }

    // ── approve ───────────────────────────────────────────────────────────
    [Fact]
    public void Approve_raises_one_event_and_stamps_the_approver()
    {
        var run = Approved();
        Assert.Equal(AiWorkflowRunStatus.Approved, run.Status);
        Assert.NotNull(run.ApprovedAt);
        var ev = Assert.Single(run.DomainEvents.OfType<AiWorkflowRunApproved>());
        Assert.Equal(Approver, ev.ApprovedByUserId);
        Assert.Equal(run.Id.Value, ev.AiWorkflowRunId);
    }

    [Fact]
    public void A_run_cannot_be_approved_twice() =>
        Assert.Throws<AiOrchestrationDomainException>(() => Approved().Approve(Guid.NewGuid()));

    // ── reject ────────────────────────────────────────────────────────────
    [Fact]
    public void Reject_records_reason_and_wipes_the_credential()
    {
        var run = DraftWithStep();
        run.Reject("  not needed ");
        Assert.Equal(AiWorkflowRunStatus.Rejected, run.Status);
        Assert.Equal("not needed", run.RejectionReason);
        Assert.Null(run.RequesterBearerToken);
    }

    [Fact]
    public void Reject_requires_a_reason() =>
        Assert.Throws<AiOrchestrationDomainException>(() => DraftWithStep().Reject(" "));

    [Fact]
    public void An_approved_run_cannot_be_rejected() =>
        Assert.Throws<AiOrchestrationDomainException>(() => Approved().Reject("too late"));

    [Fact]
    public void A_rejected_run_can_never_be_approved_or_executed()
    {
        var run = DraftWithStep();
        run.Reject("no");
        Assert.Throws<AiOrchestrationDomainException>(() => run.Approve(Approver));
        Assert.Throws<AiOrchestrationDomainException>(() => run.MarkExecuting());
    }

    // ── execute / complete / fail ─────────────────────────────────────────
    [Fact]
    public void Executing_requires_approval_first() =>
        Assert.Throws<AiOrchestrationDomainException>(() => DraftWithStep().MarkExecuting());

    [Fact]
    public void Complete_clears_token_sets_time_and_raises_event()
    {
        var run = Executing();
        run.MarkCompleted();
        Assert.Equal(AiWorkflowRunStatus.Completed, run.Status);
        Assert.NotNull(run.CompletedAt);
        Assert.Null(run.RequesterBearerToken);
        Assert.Single(run.DomainEvents.OfType<AiWorkflowRunCompleted>());
    }

    [Fact]
    public void Fail_records_reason_clears_token_and_raises_event()
    {
        var run = Executing();
        run.MarkFailed("  step 1 broke ");
        Assert.Equal(AiWorkflowRunStatus.Failed, run.Status);
        Assert.Equal("step 1 broke", run.FailureReason);
        Assert.Null(run.RequesterBearerToken);
        Assert.Single(run.DomainEvents.OfType<AiWorkflowRunFailed>());
    }

    [Fact]
    public void Fail_requires_a_reason() =>
        Assert.Throws<AiOrchestrationDomainException>(() => Executing().MarkFailed(""));

    [Fact]
    public void Complete_and_fail_only_work_from_executing()
    {
        Assert.Throws<AiOrchestrationDomainException>(() => Approved().MarkCompleted());
        Assert.Throws<AiOrchestrationDomainException>(() => Approved().MarkFailed("x"));
        Assert.Throws<AiOrchestrationDomainException>(() => DraftWithStep().MarkCompleted());
    }

    [Fact]
    public void Terminal_runs_cannot_move_again()
    {
        var done = Executing(); done.MarkCompleted();
        Assert.Throws<AiOrchestrationDomainException>(() => done.MarkFailed("x"));
        Assert.Throws<AiOrchestrationDomainException>(() => done.MarkExecuting());

        var failed = Executing(); failed.MarkFailed("x");
        Assert.Throws<AiOrchestrationDomainException>(() => failed.MarkCompleted());
    }
}
