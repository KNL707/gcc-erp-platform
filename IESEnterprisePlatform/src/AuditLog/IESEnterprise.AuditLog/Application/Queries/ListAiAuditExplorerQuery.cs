using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.AuditLog.Application.Queries;

/// <summary>
/// Admin/auditor AI audit explorer. Scope is enforced in the handler using
/// <paramref name="CanReadAll"/> and effective BUs — never trust client-only flags.
/// </summary>
public sealed record ListAiAuditExplorerQuery(
    Guid TenantId,
    string TenantSlug,
    Guid CallerUserId,
    bool CanReadAll,
    IReadOnlyList<Guid> EffectiveBusinessUnitIds,
    string? ChangeOrigin,
    string? Feature,
    string? Path,
    string? EntityType,
    Guid? ActorUserId,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    int Take = 100) : IRequest<IReadOnlyList<AiAuditExplorerItem>>;

public sealed record AiAuditExplorerItem(
    Guid Id,
    DateTimeOffset OccurredAt,
    string Action,
    string EntityType,
    string EntityId,
    string EntityDescription,
    string? Feature,
    string? Path,
    string? ChangeOrigin,
    Guid? AiCorrelationId,
    Guid? ParentCorrelationId,
    Guid ActorUserId,
    string ActorDisplayName,
    Guid? RequestedByUserId,
    Guid? ApprovedByUserId,
    Guid? BusinessUnitId);

internal sealed class ListAiAuditExplorerHandler(
    IAuditEntryRepository repository) : IRequestHandler<ListAiAuditExplorerQuery, IReadOnlyList<AiAuditExplorerItem>>
{
    public async Task<IReadOnlyList<AiAuditExplorerItem>> Handle(
        ListAiAuditExplorerQuery request, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(request.TenantId);
        var entries = await repository.ListAiAuditExplorerAsync(
            tenantId,
            request.TenantSlug,
            request.CallerUserId,
            request.CanReadAll,
            request.EffectiveBusinessUnitIds,
            request.ChangeOrigin,
            request.Feature,
            request.Path,
            request.EntityType,
            request.ActorUserId,
            request.FromUtc,
            request.ToUtc,
            request.Take,
            cancellationToken);

        return entries.Select(e => new AiAuditExplorerItem(
            e.Id.Value,
            e.OccurredAt,
            e.Action,
            e.EntityType,
            e.EntityId,
            e.EntityDescription,
            e.Feature,
            e.Path,
            e.ChangeOrigin,
            e.AiCorrelationId,
            e.ParentCorrelationId,
            e.ActorUserId,
            e.ActorDisplayName,
            e.RequestedByUserId,
            e.ApprovedByUserId,
            e.BusinessUnitId)).ToList();
    }
}
