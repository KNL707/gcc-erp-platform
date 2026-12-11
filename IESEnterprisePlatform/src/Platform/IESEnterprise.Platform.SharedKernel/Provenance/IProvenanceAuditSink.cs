using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IESEnterprise.Platform.SharedKernel.Provenance;

/// <summary>
/// Platform-layer sink. Implementation lives in AuditLog (ADR-004 — no cross-context reference from modules to AuditLog).
/// Wired in Api composition root.
/// </summary>
public interface IProvenanceAuditSink
{
    /// <summary>
    /// Writes one or more AuditEntry rows for the successful command.
    /// Must be idempotent for the unique key (TenantId, AiCorrelationId, EntityType, EntityId, Action).
    /// Best-effort: failures should be logged; domain write already committed.
    /// </summary>
    Task RecordAsync(
        WriteProvenance provenance,
        IReadOnlyList<ProvenanceTouch> touched,
        Guid tenantId,
        string tenantSlug,
        Guid? businessUnitId,
        Guid actorUserId,
        string actorDisplayName,
        string actorEmail,
        CancellationToken ct);
}
