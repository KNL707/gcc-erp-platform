using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;

namespace IESEnterprise.AuditLog.Application.Queries;

/// <summary>
/// Current-user AI activity. Tenant and user come from the resolved API context — never from a userId query param.
/// </summary>
public sealed record ListMyAiActivityQuery(int Take = 50) : IRequest<IReadOnlyList<MyAiActivityItem>>;

public sealed record MyAiActivityItem(
    DateTimeOffset OccurredAt,
    string? Feature,
    string? Path,
    string EntityType,
    string? EntityDescription,
    string Action,
    Guid? EntityId,
    Guid? AiCorrelationId,
    string? ChangeOrigin);

/// <summary>
/// Handler skeleton — implement against AuditEntry repository filtered by:
///   ChangeOrigin in (AiAgent, System-with-parent),
///   RequestedByUserId or ApprovedByUserId == current user,
///   TenantId from tenant context.
/// Register and map GET /api/auditlog/my-ai-activity (no userId query param).
/// </summary>
internal sealed class ListMyAiActivityHandler : IRequestHandler<ListMyAiActivityQuery, IReadOnlyList<MyAiActivityItem>>
{
    // Inject IAuditEntryReadRepository + ICurrentUserContext / tenant context when wiring the real query.
    public Task<IReadOnlyList<MyAiActivityItem>> Handle(ListMyAiActivityQuery request, CancellationToken cancellationToken)
    {
        // Placeholder until repository query is filled: return empty so the page compiles and runs.
        IReadOnlyList<MyAiActivityItem> empty = Array.Empty<MyAiActivityItem>();
        return Task.FromResult(empty);
    }
}
