using System.Text.Json;

namespace IESEnterprise.Web.Services.Ai;

public sealed record AiPendingAction(string ToolName, string Description, JsonElement Arguments);

public interface IAiWriteConfirmationService
{
    Task<bool> ConfirmAsync(AiPendingAction action, CancellationToken ct);
}

/// <summary>
/// Fail-safe default — denies every write until AI-2's real
/// RadzenDialogWriteConfirmationService replaces this registration.
/// Deliberately not an auto-approve stub: per Ground Rule #2, no write
/// should ever be reachable without an explicit confirmation UI existing.
/// </summary>
public sealed class DenyAllWriteConfirmationService : IAiWriteConfirmationService
{
    public Task<bool> ConfirmAsync(AiPendingAction action, CancellationToken ct) => Task.FromResult(false);
}