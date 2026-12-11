using System;
using System.Collections.Generic;

namespace IESEnterprise.Platform.SharedKernel.Provenance;

/// <summary>
/// Request- or message-scoped provenance on the API side only.
/// Web must never register an ambient implementation (Blazor circuit lifetime).
/// </summary>
public interface IWriteProvenanceAccessor
{
    WriteProvenance? Current { get; }

    void Set(WriteProvenance provenance);

    /// <summary>
    /// Records that the handler wrote/changed an entity.
    /// No-op when Current is null or Origin is User (or System without parent).
    /// </summary>
    void Touch(string entityType, Guid entityId, string action);

    IReadOnlyList<ProvenanceTouch> Touched { get; }

    void Clear();
}
