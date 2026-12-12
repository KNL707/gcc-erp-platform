Apply into Opportunity.cs (cannot partial private setters easily — paste properties + method into the class body).

```csharp
/// <summary>User | AiAgent | System — null means pre-provenance / treat as User in UI.</summary>
public string? ChangeOrigin { get; private set; }

/// <summary>Chat pending-action id or workflow step id.</summary>
public Guid? AiCorrelationId { get; private set; }

/// <summary>
/// Applies write provenance when the write is AI/system attributed. No-op for null or User origin.
/// </summary>
public void ApplyProvenance(IESEnterprise.Platform.SharedKernel.Provenance.WriteProvenance? provenance)
{
    if (provenance is null) return;
    if (provenance.Origin == IESEnterprise.Platform.SharedKernel.Provenance.ChangeOrigin.User)
        return;

    ChangeOrigin = provenance.Origin;
    if (provenance.CorrelationId is Guid cid)
        AiCorrelationId = cid;
}
```
