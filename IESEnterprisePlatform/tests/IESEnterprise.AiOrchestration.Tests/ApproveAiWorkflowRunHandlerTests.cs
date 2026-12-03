using IESEnterprise.AiOrchestration.Application.Commands;
using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.Exceptions;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.AiOrchestration.Tests;

/// <summary>P3-01: approval re-validates tool scope against the APPROVER's current roles.</summary>
public sealed class ApproveAiWorkflowRunHandlerTests
{
    private const string Slug = "acme";
    private static readonly Guid Requester = Guid.NewGuid();
    private static readonly Guid Approver = Guid.NewGuid();

    private static (AiWorkflowRun Run, FakeRunRepository Repo) Setup(params string[] tools)
    {
        var run = AiWorkflowRun.CreateDraft(new TenantId(Guid.NewGuid()), Guid.NewGuid(), Requester, "goal", "tok");
        var i = 1;
        foreach (var t in tools) run.AddStep(i++, t, "{}", "r");
        return (run, new FakeRunRepository(run));
    }

    private static ApproveAiWorkflowRunCommand Cmd(AiWorkflowRun run, Guid approver, params string[] roles) =>
        new(run.TenantId.Value, Slug, run.BusinessUnitId, run.Id.Value, approver, roles);

    [Fact]
    public async Task Approver_with_matching_scope_approves_and_run_is_saved()
    {
        var (run, repo) = Setup("crm_list_leads", "crm_create_lead");
        await new ApproveAiWorkflowRunHandler(repo).Handle(Cmd(run, Approver, "CRM Manager"), default);

        Assert.Equal(AiWorkflowRunStatus.Approved, run.Status);
        Assert.Equal(Approver, run.ApprovedByUserId);
        Assert.Equal(1, repo.UpdateCount);
    }

    [Fact]
    public async Task Approver_missing_scope_for_any_step_rejects_the_whole_approval()
    {
        var (run, repo) = Setup("crm_list_leads", "sales_create_quote");
        var ex = await Assert.ThrowsAsync<AiOrchestrationDomainException>(() =>
            new ApproveAiWorkflowRunHandler(repo).Handle(Cmd(run, Approver, "CRM Manager"), default));

        Assert.Contains("sales_create_quote", ex.Message);
        Assert.DoesNotContain("crm_list_leads", ex.Message);   // only the out-of-scope step is named
        Assert.Equal(AiWorkflowRunStatus.Draft, run.Status);
        Assert.Equal(0, repo.UpdateCount);
    }

    [Fact]
    public async Task Super_admin_can_approve_any_step()
    {
        var (run, repo) = Setup("crm_list_leads", "sales_create_quote", "campaign_list_segments");
        await new ApproveAiWorkflowRunHandler(repo).Handle(Cmd(run, Approver, "Security Administrator"), default);
        Assert.Equal(AiWorkflowRunStatus.Approved, run.Status);
    }

    [Fact]
    public async Task Approver_with_no_roles_cannot_approve()
    {
        var (run, repo) = Setup("crm_list_leads");
        await Assert.ThrowsAsync<AiOrchestrationDomainException>(() =>
            new ApproveAiWorkflowRunHandler(repo).Handle(Cmd(run, Approver), default));
        Assert.Equal(AiWorkflowRunStatus.Draft, run.Status);
    }

    [Fact]
    public async Task Requester_cannot_approve_their_own_run_even_with_full_scope()
    {
        var (run, repo) = Setup("crm_list_leads");
        await Assert.ThrowsAsync<AiOrchestrationDomainException>(() =>
            new ApproveAiWorkflowRunHandler(repo).Handle(Cmd(run, Requester, "Security Administrator"), default));
        Assert.Equal(AiWorkflowRunStatus.Draft, run.Status);
        Assert.Equal(0, repo.UpdateCount);
    }

    [Fact]
    public async Task Unknown_run_is_reported()
    {
        var (run, _) = Setup("crm_list_leads");
        var emptyRepo = new FakeRunRepository();
        await Assert.ThrowsAsync<AiOrchestrationDomainException>(() =>
            new ApproveAiWorkflowRunHandler(emptyRepo).Handle(Cmd(run, Approver, "CRM Manager"), default));
    }
}
