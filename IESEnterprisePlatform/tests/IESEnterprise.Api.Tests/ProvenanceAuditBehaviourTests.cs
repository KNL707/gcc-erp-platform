using System.Security.Claims;
using IESEnterprise.Api.Behaviours;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Provenance;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace IESEnterprise.Api.Tests;

public interface ICommandStub : IRequest<string> { }
public interface ISystemCommandStub : ICommandStub { }
public sealed record StubCommand(Guid BusinessUnitId) : ICommandStub;
public sealed record StubSystemCommand : ISystemCommandStub;
public sealed record StubQuery : IRequest<string>;
[AiWriteDenied] public sealed record StubDeniedCommand : ICommandStub;

public sealed class ProvenanceAuditBehaviourTests
{
    private static readonly Guid TokenUser = Guid.NewGuid();
    private static readonly Guid SpoofedUser = Guid.NewGuid();

    private static (IProvenanceAuditSink Sink, Func<TReq, Task<string>> Run) Build<TReq>(
        WriteProvenance? provenance, bool sinkThrows = false, ProvenanceCommandScope? scope = null) where TReq : notnull, IRequest<string>
    {
        var accessor = new WriteProvenanceAccessor();
        if (provenance is not null) accessor.Set(provenance);

        var sink = Substitute.For<IProvenanceAuditSink>();
        if (sinkThrows)
            sink.RecordAsync(default!, default!, default, default!, default, default, default!, default!, default)
                .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("boom")));

        var tenant = Substitute.For<ITenantContext>();
        tenant.CurrentTenantId.Returns(new TenantId(Guid.NewGuid()));
        tenant.CurrentTenantSlug.Returns("demo");

        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("sub", TokenUser.ToString()), new Claim("name", "Real User")], "test"))
        };
        var httpAccessor = Substitute.For<IHttpContextAccessor>();
        httpAccessor.HttpContext.Returns(http);

        var behaviour = new ProvenanceAuditBehaviour<TReq, string>(
            accessor, scope ?? new ProvenanceCommandScope(), sink, tenant, httpAccessor,
            NullLogger<ProvenanceAuditBehaviour<TReq, string>>.Instance);

        return (sink, req => behaviour.Handle(req, ct => Task.FromResult("ok"), CancellationToken.None));
        // If your MediatR RequestHandlerDelegate is parameterless, use: () => Task.FromResult("ok")
    }

    private static WriteProvenance Prov() => new(
        ChangeOrigin.AiAgent, Guid.NewGuid(), AiWritePath.Chat, "crm_create_lead",
        SpoofedUser, SpoofedUser, null);

    [Fact]
    public async Task Command_is_audited_with_token_actor_and_command_bu()
    {
        var (sink, run) = Build<StubCommand>(Prov());
        var bu = Guid.NewGuid();
        Assert.Equal("ok", await run(new StubCommand(bu)));

        await sink.Received(1).RecordAsync(
            Arg.Any<WriteProvenance>(),
            Arg.Is<IReadOnlyList<ProvenanceTouch>>(t => t.Count == 1 && t[0].EntityType == "Transaction"),
            Arg.Any<Guid>(), "demo", bu, TokenUser, "Real User", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Query_is_not_audited()
    {
        var (sink, run) = Build<StubQuery>(Prov());
        await run(new StubQuery());
        await sink.DidNotReceiveWithAnyArgs().RecordAsync(default!, default!, default, default!, default, default, default!, default!, default);
    }

    [Fact]
    public async Task System_command_is_not_audited_so_sink_cannot_recurse()
    {
        var (sink, run) = Build<StubSystemCommand>(Prov());
        await run(new StubSystemCommand());
        await sink.DidNotReceiveWithAnyArgs().RecordAsync(default!, default!, default, default!, default, default, default!, default!, default);
    }

    [Fact]
    public async Task No_provenance_means_no_audit()
    {
        var (sink, run) = Build<StubCommand>(null);
        await run(new StubCommand(Guid.NewGuid()));
        await sink.DidNotReceiveWithAnyArgs().RecordAsync(default!, default!, default, default!, default, default, default!, default!, default);
    }

    [Fact]
    public async Task Sink_failure_does_not_fail_the_request()
    {
        var (_, run) = Build<StubCommand>(Prov(), sinkThrows: true);
        Assert.Equal("ok", await run(new StubCommand(Guid.NewGuid())));
    }

    [Fact]
    public async Task Nested_command_does_not_record_only_the_outermost_does()
    {
        var scope = new ProvenanceCommandScope();
        scope.Enter();   // simulate being dispatched from inside another handler
        var (sink, run) = Build<StubCommand>(Prov(), scope: scope);
        await run(new StubCommand(Guid.NewGuid()));
        await sink.DidNotReceiveWithAnyArgs().RecordAsync(default!, default!, default, default!, default, default, default!, default!, default);
        Assert.Equal(1, scope.Depth);   // behaviour restored the counter
    }

    [Fact]
    public async Task Denied_command_is_blocked_for_ai_attributed_requests_before_the_handler_runs()
    {
        var (sink, run) = Build<StubDeniedCommand>(Prov());
        await Assert.ThrowsAsync<AiWriteDeniedDomainException>(() => run(new StubDeniedCommand()));
        await sink.DidNotReceiveWithAnyArgs().RecordAsync(default!, default!, default, default!, default, default, default!, default!, default);
    }

    [Fact]
    public async Task Denied_command_is_not_blocked_without_ai_provenance()
    {
        var (_, run) = Build<StubDeniedCommand>(null);
        Assert.Equal("ok", await run(new StubDeniedCommand()));
    }
}
