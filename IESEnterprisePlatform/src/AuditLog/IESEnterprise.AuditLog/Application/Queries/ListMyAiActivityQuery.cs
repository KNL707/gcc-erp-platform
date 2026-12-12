using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.AuditLog.Application.Queries;

/// <summary>
/// Current-user AI activity. Tenant and user are set by the API endpoint from the token — never from a userId query param.
/// </summary>
public sealed record ListMyAiActivityQuery(
    Guid TenantId,
    string TenantSlug,
    Guid UserId,
    int Take = 50) : IRequest<IReadOnlyList<MyAiActivityItem>>;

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

internal sealed class ListMyAiActivityHandler(
    IAuditEntryRepository repository) : IRequestHandler<ListMyAiActivityQuery, IReadOnlyList<MyAiActivityItem>>
{
    public async Task<IReadOnlyList<MyAiActivityItem>> Handle(
        ListMyAiActivityQuery request, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(request.TenantId);
        var entries = await repository.ListMyAiActivityAsync(
            tenantId, request.TenantSlug, request.UserId, request.Take, cancellationToken);

        return entries.Select(e =>
        {
            Guid? entityGuid = Guid.TryParse(e.EntityId, out var g) ? g : null;
            return new MyAiActivityItem(
                e.OccurredAt,
                e.Feature,
                e.Path,
                e.EntityType,
                e.EntityDescription,
                e.Action,
                entityGuid,
                e.AiCorrelationId,
                e.ChangeOrigin);
        }).ToList();
    }
}
