using System;
using System.Collections.Generic;

namespace IESEnterprise.Platform.SharedKernel.Provenance;

public sealed class WriteProvenanceAccessor : IWriteProvenanceAccessor
{
    private readonly List<ProvenanceTouch> _touched = new();

    public WriteProvenance? Current { get; private set; }

    public IReadOnlyList<ProvenanceTouch> Touched => _touched;

    public void Set(WriteProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        if (!ChangeOrigin.IsKnown(provenance.Origin))
            throw new ArgumentException($"Unknown ChangeOrigin: {provenance.Origin}", nameof(provenance));

        Current = provenance;
        _touched.Clear();
    }

    public void Touch(string entityType, Guid entityId, string action)
    {
        if (Current is null || !Current.IsAiOrSystemWithParent)
            return;

        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("EntityType is required.", nameof(entityType));
        if (string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("Action is required.", nameof(action));
        if (entityId == Guid.Empty)
            throw new ArgumentException("EntityId must be non-empty.", nameof(entityId));

        _touched.Add(new ProvenanceTouch(entityType.Trim(), entityId, action.Trim()));
    }

    public void Clear()
    {
        Current = null;
        _touched.Clear();
    }
}
