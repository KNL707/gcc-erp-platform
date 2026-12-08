using System.Collections.Concurrent;

namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P7-04: coalesce repeated autonomous recompute storms (e.g. many LeadCreated in a burst).
/// Process-local only — good enough for single-instance / development; multi-node needs a shared store later.
/// </summary>
public static class AiAutonomyDebounce
{
    private static readonly ConcurrentDictionary<string, DateTimeOffset> LastRun = new(StringComparer.Ordinal);

    /// <summary>Default window for lead/opportunity recompute storms.</summary>
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Returns true if this key may run now (and records the attempt).
    /// Returns false if the same key ran within <paramref name="window"/>.
    /// </summary>
    public static bool TryAcquire(string key, TimeSpan? window = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            return true;

        var w = window ?? DefaultWindow;
        var now = DateTimeOffset.UtcNow;

        while (true)
        {
            if (LastRun.TryGetValue(key, out var prev))
            {
                if (now - prev < w)
                    return false;

                if (LastRun.TryUpdate(key, now, prev))
                    return true;

                continue;
            }

            if (LastRun.TryAdd(key, now))
                return true;
        }
    }

    /// <summary>Test helper — clear process state.</summary>
    public static void ResetForTests() => LastRun.Clear();
}
