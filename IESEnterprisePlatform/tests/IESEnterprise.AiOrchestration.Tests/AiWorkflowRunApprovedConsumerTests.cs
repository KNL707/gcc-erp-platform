using System.Net;
using System.Text;
using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.DomainEvents;
using IESEnterprise.AiOrchestration.Infrastructure.Messaging;
using IESEnterprise.McpServer.Services;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace IESEnterprise.AiOrchestration.Tests;

/// <summary>P3-01 / P2-01: dispatch, credential use, per-step persistence and idempotent redelivery.</summary>
public sealed class AiWorkflowRunApprovedConsumerTests
{
    private const string Slug = "acme";
    private static readonly Guid Requester = Guid.NewGuid();
    private static readonly Guid Approver = Guid.NewGuid();

    private sealed class FakeTenant(Guid id, bool resolved = true) : ITenantContext
    {
        public TenantId CurrentTenantId { get; } = new(id);
        public string CurrentTenantSlug => Slug;
        public bool IsResolved { get; } = resolved;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Requests.Add(request); return Task.FromResult(respond(request)); }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed record Harness(
        AiWorkflowRunApprovedConsumer Consumer, FakeRunRepository Repo, StubHandler Http,
        IMediator Mediator, ConsumeContext<AiWorkflowRunApproved> Context, AiWorkflowRun Run);

    private static Harness Build(AiWorkflowRun run, Func<HttpRequestMessage, HttpResponseMessage>? respond = null, bool tenantResolved = true)
    {
        var repo = new FakeRunRepository(run);
        var http = new StubHandler(respond ?? (_ => Json("[]")));
        var mediator = Substitute.For<IMediator>();
        var ctx = Substitute.For<ConsumeContext<AiWorkflowRunApproved>>();
        ctx.Message.Returns(new AiWorkflowRunApproved(run.Id.Value, run.TenantId.Value, run.BusinessUnitId, Approver, DateTimeOffset.UtcNow));
        ctx.CancellationToken.Returns(CancellationToken.None);
        var client = new McpApiClient(new HttpClient(http) { BaseAddress = new Uri("http://api.test") });
        var consumer = new AiWorkflowRunApprovedConsumer(
            repo, client, new FakeTenant(run.TenantId.Value, tenantResolved), mediator,
            NullLogger<AiWorkflowRunApprovedConsumer>.Instance);
        return new Harness(consumer, repo, http, mediator, ctx, run);
    }

    private static AiWorkflowRun ApprovedRun(string? token, params (string Tool, string Args)[] steps)
    {
        var run = AiWorkflowRun.CreateDraft(new TenantId(Guid.NewGuid()), Guid.NewGuid(), Requester, "goal", token);
        var i = 1;
        foreach (var (tool, args) in steps) run.AddStep(i++, tool, args, "r");
        run.Approve(Approver);
        return run;
    }

    private static int AuditCalls(IMediator m) => m.ReceivedCalls().Count(c => c.GetMethodInfo().Name == "Send");

    [Fact]
    public async Task Happy_path_runs_every_step_with_the_requesters_token_and_tenant_header()
    {
        var run = ApprovedRun("requester-token", ("crm_list_leads", "{}"), ("crm_list_accounts", "{}"));
        var h = Build(run);

        await h.Consumer.Consume(h.Context);

        Assert.Equal(AiWorkflowRunStatus.Completed, run.Status);
        Assert.All(run.Steps, s => Assert.Equal(AiWorkflowStepStatus.Succeeded, s.Status));
        Assert.Equal(2, h.Http.Requests.Count);
        Assert.All(h.Http.Requests, r =>
        {
            Assert.Equal("Bearer", r.Headers.Authorization!.Scheme);
            Assert.Equal("requester-token", r.Headers.Authorization!.Parameter);
            Assert.Equal(Slug, r.Headers.GetValues("X-Tenant-Slug").Single());
        });
        Assert.Contains("/api/crm/leads", h.Http.Requests[0].RequestUri!.PathAndQuery);
        Assert.Contains("/api/crm/accounts", h.Http.Requests[1].RequestUri!.PathAndQuery);
        Assert.Null(run.RequesterBearerToken);        // wiped on completion
        Assert.Equal(2, AuditCalls(h.Mediator));       // one audit entry per step
    }

    [Fact]
    public async Task Run_state_is_saved_after_every_step_not_only_at_the_end()
    {
        var run = ApprovedRun("t", ("crm_list_leads", "{}"), ("crm_list_accounts", "{}"));
        var h = Build(run);

        await h.Consumer.Consume(h.Context);

        // Save 0: Approved->Executing. Save 1: after step 1. Save 2: after step 2. Save 3: Completed.
        Assert.Equal(4, h.Repo.Saves.Count);
        Assert.Equal(new[] { AiWorkflowStepStatus.Succeeded, AiWorkflowStepStatus.Pending }, h.Repo.Saves[1].Steps);
        Assert.Equal(AiWorkflowRunStatus.Executing, h.Repo.Saves[1].Run);
        Assert.Equal(AiWorkflowRunStatus.Completed, h.Repo.Saves[3].Run);
    }

    [Fact]
    public async Task A_failing_step_fails_the_run_and_leaves_later_steps_pending()
    {
        var run = ApprovedRun("t", ("crm_list_leads", "{}"), ("crm_list_accounts", "{}"));
        var h = Build(run, _ => Json("{\"errors\":[\"nope\"]}", HttpStatusCode.InternalServerError));

        await h.Consumer.Consume(h.Context);

        Assert.Equal(AiWorkflowRunStatus.Failed, run.Status);
        Assert.Contains("crm_list_leads", run.FailureReason);
        Assert.Equal(AiWorkflowStepStatus.Failed, run.Steps[0].Status);
        Assert.Equal(AiWorkflowStepStatus.Pending, run.Steps[1].Status);
        Assert.Single(h.Http.Requests);                // step 2 never attempted
        Assert.Null(run.RequesterBearerToken);
    }

    [Fact]
    public async Task Unknown_tool_fails_the_run_instead_of_being_ignored()
    {
        var run = ApprovedRun("t", ("not_a_real_tool", "{}"));
        var h = Build(run);

        await h.Consumer.Consume(h.Context);

        Assert.Equal(AiWorkflowRunStatus.Failed, run.Status);
        Assert.Contains("Unknown or unsupported tool", run.FailureReason);
        Assert.Empty(h.Http.Requests);
    }

    [Fact]
    public async Task Redelivery_of_an_executing_run_resumes_and_skips_succeeded_steps()
    {
        var run = ApprovedRun("t", ("crm_list_leads", "{}"), ("crm_list_accounts", "{}"));
        run.MarkExecuting();
        run.Steps[0].MarkSucceeded("[]");                // crash happened after step 1
        var h = Build(run);

        await h.Consumer.Consume(h.Context);

        Assert.Equal(AiWorkflowRunStatus.Completed, run.Status);
        var only = Assert.Single(h.Http.Requests);       // step 1 NOT repeated
        Assert.Contains("/api/crm/accounts", only.RequestUri!.PathAndQuery);
    }

    [Theory]
    [InlineData(AiWorkflowRunStatus.Completed)]
    [InlineData(AiWorkflowRunStatus.Failed)]
    public async Task Terminal_runs_are_a_no_op(AiWorkflowRunStatus terminal)
    {
        var run = ApprovedRun("t", ("crm_list_leads", "{}"));
        run.MarkExecuting();
        if (terminal == AiWorkflowRunStatus.Completed) run.MarkCompleted(); else run.MarkFailed("earlier failure");
        var h = Build(run);

        await h.Consumer.Consume(h.Context);

        Assert.Equal(terminal, run.Status);
        Assert.Empty(h.Http.Requests);
        Assert.Equal(0, h.Repo.UpdateCount);
    }

    [Fact]
    public async Task Run_without_a_stored_token_fails_and_makes_no_calls()
    {
        var run = ApprovedRun(token: null, ("crm_list_leads", "{}"));
        var h = Build(run);

        await h.Consumer.Consume(h.Context);

        Assert.Equal(AiWorkflowRunStatus.Failed, run.Status);
        Assert.Contains("bearer token", run.FailureReason, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(h.Http.Requests);
    }

    [Fact]
    public async Task Unresolved_tenant_does_nothing()
    {
        var run = ApprovedRun("t", ("crm_list_leads", "{}"));
        var h = Build(run, tenantResolved: false);

        await h.Consumer.Consume(h.Context);

        Assert.Equal(AiWorkflowRunStatus.Approved, run.Status);
        Assert.Empty(h.Http.Requests);
        Assert.Equal(0, h.Repo.UpdateCount);
    }

    [Fact]
    public async Task Missing_run_does_nothing()
    {
        var run = ApprovedRun("t", ("crm_list_leads", "{}"));
        var h = Build(run);
        h.Context.Message.Returns(new AiWorkflowRunApproved(Guid.NewGuid(), run.TenantId.Value, run.BusinessUnitId, Approver, DateTimeOffset.UtcNow));

        await h.Consumer.Consume(h.Context);

        Assert.Empty(h.Http.Requests);
        Assert.Equal(AiWorkflowRunStatus.Approved, run.Status);
    }
}
