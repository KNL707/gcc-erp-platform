using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Commands;

public sealed record ListAccessRequestsQuery : IRequest<IReadOnlyList<AccessRequestResponse>>;
public sealed record MarkAccessRequestReviewedCommand(Guid Id) : IRequest;
public sealed record MarkAccessRequestActionedCommand(Guid Id) : IRequest;
public sealed record DismissAccessRequestCommand(Guid Id) : IRequest;

public sealed record AccessRequestResponse(
    Guid Id, string FullName, string Email, string CompanyName, string? Message,
    string Status, DateTimeOffset SubmittedAt, DateTimeOffset? ReviewedAt);

internal sealed class ListAccessRequestsHandler(IAccessRequestRepository repo)
    : IRequestHandler<ListAccessRequestsQuery, IReadOnlyList<AccessRequestResponse>>
{
    public async Task<IReadOnlyList<AccessRequestResponse>> Handle(ListAccessRequestsQuery q, CancellationToken ct)
    {
        var requests = await repo.GetAllAsync(ct);
        return requests.Select(r => new AccessRequestResponse(
            r.Id.Value, r.FullName, r.Email, r.CompanyName, r.Message,
            r.Status.ToString(), r.SubmittedAt, r.ReviewedAt)).ToList();
    }
}

internal sealed class MarkAccessRequestReviewedHandler(IAccessRequestRepository repo) : IRequestHandler<MarkAccessRequestReviewedCommand>
{
    public async Task Handle(MarkAccessRequestReviewedCommand cmd, CancellationToken ct)
    {
        var request = await repo.FindByIdAsync(new AccessRequestId(cmd.Id), ct)
            ?? throw new InvalidOperationException("Access request not found.");
        request.MarkReviewed(Guid.Empty); // no operator-identity plumbing in OpsPortal auth yet — matches this file's own anonymous posture
        await repo.UpdateAsync(request, ct);
    }
}

internal sealed class MarkAccessRequestActionedHandler(IAccessRequestRepository repo) : IRequestHandler<MarkAccessRequestActionedCommand>
{
    public async Task Handle(MarkAccessRequestActionedCommand cmd, CancellationToken ct)
    {
        var request = await repo.FindByIdAsync(new AccessRequestId(cmd.Id), ct)
            ?? throw new InvalidOperationException("Access request not found.");
        request.MarkActioned(Guid.Empty);
        await repo.UpdateAsync(request, ct);
    }
}

internal sealed class DismissAccessRequestHandler(IAccessRequestRepository repo) : IRequestHandler<DismissAccessRequestCommand>
{
    public async Task Handle(DismissAccessRequestCommand cmd, CancellationToken ct)
    {
        var request = await repo.FindByIdAsync(new AccessRequestId(cmd.Id), ct)
            ?? throw new InvalidOperationException("Access request not found.");
        request.Dismiss(Guid.Empty);
        await repo.UpdateAsync(request, ct);
    }
}