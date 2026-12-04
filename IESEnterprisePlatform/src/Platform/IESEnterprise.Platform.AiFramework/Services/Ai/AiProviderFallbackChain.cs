using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.AiFramework.Services.Ai;

// ─────────────────────────────────────────────────────────────────────────
// Session F1 — AI Feature Framework
//
// AiProviderFallbackChain sits between AbstractAiFeature and the existing
// IAiCompletionService implementations (OllamaCompletionService,
// ClaudeCompletionService). It tries each registered provider in order,
// falls through to the next on failure, and records every attempt —
// success or failure — through IAiCallAuditSink.
//
// CONFIRMED AGAINST GATE G0 (do not silently assume otherwise later):
//   - Program.cs registers exactly ONE IAiCompletionService today:
//       builder.Services.AddScoped<IAiCompletionService, OllamaCompletionService>();
//     ClaudeCompletionService's registration is commented out, and its own
//     StreamAsync() throws NotImplementedException — even if re-registered,
//     it cannot be used by anything that calls StreamAsync today.
//   - This means IEnumerable<IAiCompletionService> resolves to a
//     single-element collection at runtime as of this session. The fallback
//     LOOP below is still written for N providers (not hardcoded to one),
//     so re-enabling Claude later (once its streaming gap is closed) is a
//     pure DI-registration change — no code here needs to move.
//   - IAiFeature calls are single-shot (CompleteAsync), not streaming, by
//     design (see IAiFeature.cs) — so ClaudeCompletionService's missing
//     StreamAsync implementation does NOT block it from being used by this
//     chain specifically, only by AiAssistOrchestrator's streaming chat path.
//     If Claude's registration is restored, it becomes immediately usable
//     here even before anyone fixes its streaming gap.
// ─────────────────────────────────────────────────────────────────────────

/// <summary>
/// Outcome of one AiProviderFallbackChain.CompleteAsync call. Distinct from
/// AiFeatureResult&lt;T&gt; — this is the raw provider-level outcome, before
/// AbstractAiFeature parses AiCompletionResult into a typed TOutput.
/// </summary>
/// <param name="Succeeded">False only when every registered provider failed.</param>
/// <param name="Completion">The successful provider's raw result. Null when Succeeded is false.</param>
/// <param name="ModelUsed">
/// Identifies which provider produced the result (currently the provider's
/// CLR type name, e.g. "OllamaCompletionService") — see the note on
/// IAiCompletionService not exposing a dedicated name/identity property
/// today. "none" when every provider failed.
/// </param>
/// <param name="Error">Human-readable summary of the last failure. Null when Succeeded is true.</param>
public sealed record AiProviderChainResult(
    bool Succeeded,
    AiCompletionResult? Completion,
    string ModelUsed,
    string? Error);

/// <summary>
/// Tries each registered <see cref="IAiCompletionService"/> in order,
/// falling through to the next on any exception, and records every attempt
/// (success and failure) through <see cref="IAiCallAuditSink"/>.
///
/// Deliberately does NOT read Tenant-level provider preference from
/// Platform.Provisioning's domain — Web's Presentation layer never reaches
/// into another bounded context's domain directly. Session F2 is expected
/// to populate <see cref="AiFeatureContext.PreferredProvider"/> before
/// constructing the context (e.g. from a tenant settings lookup already
/// routed through ApiClient), and this class just honours whatever value
/// is already on the context it's given.
/// </summary>
public sealed class AiProviderFallbackChain(
    IEnumerable<IAiCompletionService> providers,
    IAiCallAuditSink auditSink,
    ILogger<AiProviderFallbackChain> logger,
    // Optional so hosts that cannot reach the tenant registry (Web) keep working unchanged.
    // When registered (Api) it is authoritative and the chain fails closed.
    ITenantAiSettingsProvider? settingsProvider = null,
    // P4-03: optional. When registered, enforces the per-tenant daily token cap and records usage.
    IAiUsageLedger? usageLedger = null)
{
    private readonly IReadOnlyList<IAiCompletionService> _providers = providers.ToList();

    public async Task<AiProviderChainResult> CompleteAsync(
        string featureKey,
        AiFeatureContext ctx,
        IReadOnlyList<AiChatMessage> messages,
        IReadOnlyList<AiToolDefinition> tools,
        CancellationToken ct = default)
    {
        // Session F2 — tenant-level kill switch. Checked FIRST, before any
        // provider is touched and before the "no providers registered"
        // check below, so a disabled tenant never reaches a provider even
        // if one is misconfigured to always succeed. Still audited, with a
        // distinct error string, so admins reviewing the audit log can tell
        // "AI was off for this tenant" apart from "every provider failed."
        // P1-03: when a settings provider is registered it is authoritative. Fail CLOSED if the tenant's
        // settings cannot be read, because "unknown" must never mean "enabled".
        if (settingsProvider is not null)
        {
            TenantAiSettings? settings = null;
            try
            {
                settings = await settingsProvider.GetAsync(ctx.TenantId, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "{FeatureKey}: could not read tenant AI settings; failing closed.", featureKey);
            }

            if (settings is null)
            {
                const string unreadable = "AI is blocked: the tenant's AI settings could not be determined.";
                await auditSink.RecordAsync(
                    featureKey, ctx, succeeded: false, modelUsed: "none",
                    latency: TimeSpan.Zero, error: unreadable, ct);
                return new AiProviderChainResult(false, null, "none", unreadable);
            }

            ctx = ctx with
            {
                AiEnabled = ctx.AiEnabled && settings.AiEnabled,
                PreferredProvider = ctx.PreferredProvider ?? settings.PreferredProvider
            };
        }

        if (!ctx.AiEnabled)
        {
            const string disabled = "AI is disabled for this tenant (Tenant.AiEnabled = false).";
            logger.LogInformation("{FeatureKey}: blocked — {Reason}", featureKey, disabled);
            await auditSink.RecordAsync(
                featureKey, ctx, succeeded: false, modelUsed: "none",
                latency: TimeSpan.Zero, error: disabled, ct);
            return new AiProviderChainResult(false, null, "none", disabled);
        }

        // P4-03: daily token cap. Runs after the kill switch (a disabled tenant never reaches the ledger) and
        // before any provider. Fails OPEN if the ledger cannot be read: the cap protects cost, not security, so
        // a database hiccup must not take every AI feature down. The failure is logged.
        if (usageLedger is not null)
        {
            AiUsageStatus? usage = null;
            try { usage = await usageLedger.GetStatusAsync(ctx.TenantId, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "{FeatureKey}: could not read AI usage; allowing the call (cap fails open).", featureKey);
            }

            if (usage is { IsOverCap: true })
            {
                var capped = $"AI daily token cap reached for this tenant ({usage.TokensUsedToday} of {usage.DailyCap} tokens used today). Try again tomorrow or ask an administrator to raise the cap.";
                logger.LogInformation("{FeatureKey}: blocked - {Reason}", featureKey, capped);
                await auditSink.RecordAsync(
                    featureKey, ctx, succeeded: false, modelUsed: "none",
                    latency: TimeSpan.Zero, error: capped, ct);
                return new AiProviderChainResult(false, null, "none", capped);
            }
        }

        if (_providers.Count == 0)
        {
            const string noProviders = "No IAiCompletionService providers are registered in DI.";
            logger.LogError("{FeatureKey}: {Error}", featureKey, noProviders);
            return new AiProviderChainResult(false, null, "none", noProviders);
        }

        var ordered = OrderForContext(ctx);
        Exception? lastException = null;
        string? lastFailedProvider = null;

        foreach (var provider in ordered)
        {
            ct.ThrowIfCancellationRequested();

            // Identifies the provider for audit/log purposes. IAiCompletionService
            // has no dedicated name/identity property as of this session (confirmed
            // against both OllamaCompletionService.cs and ClaudeCompletionService.cs
            // during Gate G0) — using the CLR type name is a pragmatic, additive
            // choice rather than modifying either existing provider file, which
            // this session's scope does not call for.
            var providerName = provider.GetType().Name;
            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                var result = await provider.CompleteAsync(messages, tools, ct);
                sw.Stop();

                await auditSink.RecordAsync(
                    featureKey, ctx, succeeded: true, modelUsed: providerName,
                    latency: sw.Elapsed, error: null, ct);

                await RecordUsageAsync(featureKey, ctx, providerName, result, ct);

                return new AiProviderChainResult(true, result, providerName, null);
            }
            catch (OperationCanceledException)
            {
                // Caller cancellation is never a "provider failed, try the next
                // one" case — propagate immediately, don't audit as a failure.
                throw;
            }
            catch (Exception ex)
            {
                sw.Stop();
                lastException = ex;
                lastFailedProvider = providerName;

                logger.LogWarning(ex,
                    "{FeatureKey}: provider {Provider} failed after {ElapsedMs}ms — trying next provider if one remains.",
                    featureKey, providerName, sw.ElapsedMilliseconds);

                await auditSink.RecordAsync(
                    featureKey, ctx, succeeded: false, modelUsed: providerName,
                    latency: sw.Elapsed, error: ex.GetType().Name + ": " + ex.Message, ct);
            }
        }

        var exhausted =
            $"All {ordered.Count} AI provider(s) failed. Last failure was '{lastFailedProvider}': {lastException?.Message}";
        logger.LogError(lastException, "{FeatureKey}: {Error}", featureKey, exhausted);
        return new AiProviderChainResult(false, null, "none", exhausted);
    }

    /// <summary>Best-effort: a failure to record usage must never fail an AI call that already succeeded.</summary>
    private async Task RecordUsageAsync(
        string featureKey, AiFeatureContext ctx, string provider, AiCompletionResult result, CancellationToken ct)
    {
        if (usageLedger is null || (result.PromptTokens is null && result.CompletionTokens is null)) return;
        try
        {
            await usageLedger.RecordAsync(ctx.TenantId, ctx.BusinessUnitId, ctx.UserId, featureKey, provider,
                result.PromptTokens ?? 0, result.CompletionTokens ?? 0, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "{FeatureKey}: could not record AI token usage.", featureKey);
        }
    }

    /// <summary>
    /// Today this is a no-op ordering pass — with exactly one registered
    /// provider (per the Gate G0 note above), any reordering is invisible.
    /// The hook exists so that once a second provider is registered,
    /// AiFeatureContext.PreferredProvider (a soft hint, never enforced —
    /// the chain still falls through if the preferred provider fails)
    /// starts having an actual effect without touching this class again.
    /// </summary>
    private IReadOnlyList<IAiCompletionService> OrderForContext(AiFeatureContext ctx)
    {
        if (string.IsNullOrWhiteSpace(ctx.PreferredProvider))
            return _providers;

        return _providers
            .OrderByDescending(p => p.GetType().Name.Contains(
                ctx.PreferredProvider, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}