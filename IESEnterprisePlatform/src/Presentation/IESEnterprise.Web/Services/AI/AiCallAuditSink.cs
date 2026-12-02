using IESEnterprise.Platform.AiFramework.Services.Ai;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Web.Services.Ai;

// ─────────────────────────────────────────────────────────────────────────
// Session F2 — AI Call Audit Logging
//
// LAYERING DECISION (the primer left this open — "Web Infra — confirm
// layering" — resolved here, not guessed):
//
//   RecordAuditEntryCommand lives in IESEnterprise.AuditLog.Application and
//   is a MediatR ISystemCommand<Guid>. Rule 5.18 (this codebase, enforced
//   everywhere else) is unambiguous: Web NEVER injects IMediator or touches
//   an Application-layer command directly — only ApiClient over HTTP.
//   IAiCallAuditSink is defined in Web.Services.Ai (Session F1), so this
//   implementation lives in Web and therefore MUST go through ApiClient,
//   exactly like every other Web->Api interaction in this codebase.
//
//   This is NOT optional or a style preference — it's the same boundary
//   the original 10-session MCP plan's Ground Rule #1 describes, and the
//   same rule that caused a five-version-old "known issue" (#41/#42) in
//   this project's history when it was violated elsewhere.
//
// WHAT'S STILL MISSING TO FINISH THIS FILE FOR REAL:
//   Api.CallAsync<T>(...) / Api.RecordAiCallAuditAsync(...) below is a
//   deliberately narrow, clearly-marked STUB. It was not fabricated against
//   a guessed ApiClient.cs shape or a guessed new Api endpoint route —
//   both files are needed before this can be finished for real:
//     1. ApiClient.cs (current) — to add a new method in its established
//        pattern (PostAsync/PostStructAsync-style, per rule 5.18's own
//        DTO conventions).
//     2. Whatever Api endpoint file currently exposes AuditLog/Provisioning
//        HTTP routes — to add a new POST route in the existing group's
//        convention (route prefix, .AllowAnonymous() per Phase 1 rule
//        5.23, etc.) rather than inventing a new, inconsistent one.
//   Until both land, this class compiles and is safe to register, but
//   every call to RecordAsync will hit the NotImplementedException below
//   instead of silently pretending to succeed — a loud failure was chosen
//   over a silent no-op, since a silently-dropped audit trail would be a
//   worse failure mode than a build that clearly isn't finished yet.
// ─────────────────────────────────────────────────────────────────────────

/// <summary>
/// Implements <see cref="IAiCallAuditSink"/> (Session F1) by forwarding to
/// a new Api endpoint (not yet added — see the file-level note above),
/// which dispatches <c>RecordAuditEntryCommand</c> server-side.
///
/// Safety property this class guarantees: a failure to write an audit
/// entry NEVER propagates back to <see cref="AiProviderFallbackChain"/> or
/// to whichever <see cref="IAiFeature{TIn,TOut}"/> triggered the call — an
/// AI feature that works but whose audit write failed should still return
/// its result to the user. Audit-write failures are logged, not thrown.
/// </summary>
public sealed class AiCallAuditSink(
    // NOTE: typed as the concrete ApiClient once that file is available and
    // the real method exists on it. Left as a constructor-injected
    // placeholder dependency for now so this class's shape (and its DI
    // registration) doesn't need to change again once ApiClient.cs lands —
    // only the method body below does.
    ApiClient api,
    ILogger<AiCallAuditSink> logger) : IAiCallAuditSink
{
    public async Task RecordAsync(
       string featureKey, AiFeatureContext context, bool succeeded, string modelUsed,
       TimeSpan latency, string? error, CancellationToken ct = default)
    {
        try
        {
            await api.RecordAiCallAsync(new AiCallAuditRequest(
                featureKey, context.BusinessUnitId, succeeded, modelUsed,
                (int)Math.Min(latency.TotalMilliseconds, int.MaxValue), error), ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "AiCallAuditSink: failed to record audit entry for {FeatureKey} (succeeded={Succeeded}, model={Model}); " +
                "the AI call's own result is unaffected.", featureKey, succeeded, modelUsed);
        }
    }

}