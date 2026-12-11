using IESEnterprise.AuditLog.Domain.Aggregates;
using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.AuditLog.Application.Commands;

/// <summary>
/// Single write path for every audit entry, regardless of which bounded context's
/// consumer is calling it. All actor/entity display strings must already be
/// resolved by the caller — this handler never performs a cross-context lookup.
/// Provenance fields are optional trailing parameters (rule 5.24).
/// </summary>
public sealed record RecordAuditEntryCommand(
    Guid TenantId, string TenantSlug, Guid? BusinessUnitId,
    string SourceContext, string Action, Guid ActorUserId,
    string ActorDisplayName, string ActorEmail,
    string EntityType, string EntityId, string EntityDescription,
    string? DetailsJson = null,
    string? ChangeOrigin = null,
    Guid? AiCorrelationId = null,
    Guid? ParentCorrelationId = null,
    string? Path = null,
    string? Feature = null,
    Guid? RequestedByUserId = null,
    Guid? ApprovedByUserId = null) : ISystemCommand<Guid>;

internal sealed class RecordAuditEntryHandler(IAuditEntryRepository repository)
    : IRequestHandler<RecordAuditEntryCommand, Guid>
{
    public async Task<Guid> Handle(RecordAuditEntryCommand command, CancellationToken ct)
    {
        var entry = AuditEntry.Record(
            new TenantId(command.TenantId), command.BusinessUnitId,
            command.SourceContext, command.Action, command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            command.EntityType, command.EntityId, command.EntityDescription,
            command.DetailsJson,
            command.ChangeOrigin,
            command.AiCorrelationId,
            command.ParentCorrelationId,
            command.Path,
            command.Feature,
            command.RequestedByUserId,
            command.ApprovedByUserId);

        await repository.AddAsync(entry, command.TenantSlug, ct);
        return entry.Id.Value;
    }
}
