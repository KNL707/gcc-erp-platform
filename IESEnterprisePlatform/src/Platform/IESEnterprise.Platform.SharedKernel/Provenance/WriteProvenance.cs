// Target: IESEnterprisePlatform/src/Platform/IESEnterprise.Platform.SharedKernel/Provenance/WriteProvenance.cs
// (or Platform.AiFramework if SharedKernel is too low-level — prefer SharedKernel for no AI dependency)

using System;
using System.Collections.Generic;

namespace IESEnterprise.Platform.SharedKernel.Provenance;

/// <summary>
/// Closed set of change origins. Stored as nvarchar(32); never use HasConversion&lt;string&gt;() on an enum.
/// </summary>
public static class ChangeOrigin
{
    public const string User = "User";
    public const string AiAgent = "AiAgent";
    public const string System = "System";

    public static bool IsKnown(string? value) =>
        value is User or AiAgent or System;
}

/// <summary>
/// Path that produced the write. Stored as nvarchar(16).
/// </summary>
public enum AiWritePath
{
    Chat = 0,
    Workflow = 1,
    Enrichment = 2,
    Job = 3,
    Consumer = 4
}

/// <summary>
/// Immutable provenance bag for one AI/system write. Passed explicitly from Web;
/// set into request-scoped accessor on the API side.
/// </summary>
public sealed record WriteProvenance(
    string Origin,
    Guid? CorrelationId,
    AiWritePath? Path,
    string? Feature,
    Guid? RequestedByUserId,
    Guid? ApprovedByUserId,
    Guid? ParentCorrelationId)
{
    public static WriteProvenance ForChat(Guid correlationId, string feature, Guid requestedByUserId) =>
        new(ChangeOrigin.AiAgent, correlationId, AiWritePath.Chat, feature, requestedByUserId, null, null);

    public static WriteProvenance ForWorkflow(
        Guid stepId, string feature, Guid? requestedByUserId, Guid? approvedByUserId) =>
        new(ChangeOrigin.AiAgent, stepId, AiWritePath.Workflow, feature, requestedByUserId, approvedByUserId, null);

    public static WriteProvenance ForSystemChild(Guid parentCorrelationId, string feature, AiWritePath path) =>
        new(ChangeOrigin.System, Guid.NewGuid(), path, feature, null, null, parentCorrelationId);

    public bool IsAiOrSystemWithParent =>
        Origin == ChangeOrigin.AiAgent
        || (Origin == ChangeOrigin.System && ParentCorrelationId.HasValue);
}

/// <summary>
/// One entity touched during a command. Used for per-entity audit rows.
/// </summary>
public sealed record ProvenanceTouch(string EntityType, Guid EntityId, string Action);
