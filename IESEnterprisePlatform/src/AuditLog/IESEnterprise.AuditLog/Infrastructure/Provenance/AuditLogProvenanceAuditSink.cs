using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Platform.SharedKernel.Provenance;
using MediatR;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.AuditLog.Infrastructure.Provenance;

/// <summary>
/// Implements IProvenanceAuditSink by sending RecordAuditEntryCommand for each touch.
/// Idempotency relies on the unique filtered index on AuditEntries;
/// duplicate key is swallowed (log once).
/// </summary>
public sealed class AuditLogProvenanceAuditSink(
    IMediator mediator,
    ILogger<AuditLogProvenanceAuditSink> logger) : IProvenanceAuditSink
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public async Task RecordAsync(
        WriteProvenance provenance,
        IReadOnlyList<ProvenanceTouch> touched,
        Guid tenantId,
        string tenantSlug,
        Guid? businessUnitId,
        Guid actorUserId,
        string actorDisplayName,
        string actorEmail,
        CancellationToken ct)
    {
        foreach (var touch in touched)
        {
            var details = JsonSerializer.Serialize(new
            {
                changeOrigin = provenance.Origin,
                aiCorrelationId = provenance.CorrelationId,
                parentCorrelationId = provenance.ParentCorrelationId,
                path = provenance.Path?.ToString(),
                feature = provenance.Feature,
                requestedByUserId = provenance.RequestedByUserId,
                approvedByUserId = provenance.ApprovedByUserId
            }, JsonOptions);

            try
            {
                await mediator.Send(new RecordAuditEntryCommand(
                    TenantId: tenantId,
                    TenantSlug: tenantSlug,
                    BusinessUnitId: businessUnitId,
                    SourceContext: "AiProvenance",
                    Action: touch.Action,
                    ActorUserId: actorUserId,
                    ActorDisplayName: actorDisplayName,
                    ActorEmail: actorEmail,
                    EntityType: touch.EntityType,
                    EntityId: touch.EntityId.ToString(),
                    EntityDescription: $"{touch.EntityType}:{touch.EntityId:N}",
                    DetailsJson: details,
                    ChangeOrigin: provenance.Origin,
                    AiCorrelationId: provenance.CorrelationId,
                    ParentCorrelationId: provenance.ParentCorrelationId,
                    Path: provenance.Path?.ToString(),
                    Feature: provenance.Feature,
                    RequestedByUserId: provenance.RequestedByUserId,
                    ApprovedByUserId: provenance.ApprovedByUserId
                ), ct);
            }
            catch (Exception ex) when (IsDuplicateKey(ex))
            {
                logger.LogDebug(
                    "Idempotent skip for CorrelationId={CorrelationId} Entity={EntityType}/{EntityId} Action={Action}",
                    provenance.CorrelationId, touch.EntityType, touch.EntityId, touch.Action);
            }
        }
    }

    private static bool IsDuplicateKey(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e.Message.Contains("UX_AuditEntries_Provenance", StringComparison.OrdinalIgnoreCase)
                || e.Message.Contains("Cannot insert duplicate key", StringComparison.OrdinalIgnoreCase)
                || e.GetType().Name.Contains("SqlException", StringComparison.OrdinalIgnoreCase)
                   && e.Message.Contains("2627", StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}
