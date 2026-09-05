namespace IESEnterprise.Platform.AiFramework.Services.Ai;

public sealed record AiFieldDiff(string FieldLabel, string? CurrentValue, string? ProposedValue);

/// <summary>
/// One entity's worth of proposed changes within a single pending action.
/// A simple single-entity write has exactly one group. A multi-entity write
/// (e.g. crm_convert_lead — rule 5.25) has one group per entity touched or
/// created, so the confirmation dialog renders them as separate sections
/// rather than one flattened list.
/// </summary>
public sealed record AiEntityDiffGroup(
    string EntityType, Guid? EntityId, bool IsNewEntity, IReadOnlyList<AiFieldDiff> Diffs);

/// <summary>
/// Session W3 — replaces the flat (ToolName, Description, JsonElement) shape.
/// Deliberately has no top-level EntityType/EntityId (unlike the plan's own
/// literal primer) — a multi-entity action has no single "the" entity to hang
/// those on, so EntityGroups is always the source of truth, even for a
/// single-entity write (which just produces a 1-element list).
/// </summary>
public sealed record AiPendingAction(
    string ToolName, IReadOnlyList<AiEntityDiffGroup> EntityGroups, string Rationale);

public interface IAiWriteConfirmationService
{
    Task<bool> ConfirmAsync(AiPendingAction action, CancellationToken ct);
}

/// <summary>
/// Fail-safe default — denies every write until AI-2's real
/// RadzenDialogWriteConfirmationService replaces this registration.
/// </summary>
public sealed class DenyAllWriteConfirmationService : IAiWriteConfirmationService
{
    public Task<bool> ConfirmAsync(AiPendingAction action, CancellationToken ct) => Task.FromResult(false);
}