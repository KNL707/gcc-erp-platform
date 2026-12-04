using System.Text.Json;
using FluentAssertions;

namespace IESEnterprise.Architecture.Tests.AiQuality;

/// <summary>
/// P3-03 — golden sets per AI feature. These run offline (no live model):
/// they validate that expected response *shapes* still parse the way production
/// parsers do. Re-run after every model or system-prompt change (esp. 9B local).
/// </summary>
public sealed class AiGoldenSetTests
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void Lead_fit_score_golden_cases_parse_and_match_bands()
    {
        var doc = Load("lead.fit_score.json");
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var id = c.GetProperty("id").GetString();
            var raw = c.GetProperty("modelResponse").GetString()!;
            var text = StripFence(raw);

            using var parsed = JsonDocument.Parse(text);
            var score = parsed.RootElement.GetProperty("score").GetInt32();
            var rationale = parsed.RootElement.GetProperty("rationale").GetString();

            var expect = c.GetProperty("expect");
            score.Should().BeInRange(expect.GetProperty("scoreMin").GetInt32(), expect.GetProperty("scoreMax").GetInt32(), id);
            rationale.Should().NotBeNullOrWhiteSpace(id);

            if (expect.TryGetProperty("rationaleContainsAny", out var any))
            {
                any.EnumerateArray().Select(x => x.GetString()!)
                    .Any(token => rationale!.Contains(token, StringComparison.OrdinalIgnoreCase))
                    .Should().BeTrue($"{id}: rationale '{rationale}' should contain one of the expected tokens");
            }
        }
    }

    [Fact]
    public void Goal_to_workflow_golden_cases_respect_tool_allowlist()
    {
        var doc = Load("ai_orchestration.goal_to_workflow.json");
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var id = c.GetProperty("id").GetString();
            var raw = c.GetProperty("modelResponse").GetString()!;
            using var parsed = JsonDocument.Parse(raw);
            var steps = parsed.RootElement.GetProperty("steps");

            var expect = c.GetProperty("expect");
            var allowed = expect.TryGetProperty("allowedToolNames", out var a)
                ? a.EnumerateArray().Select(x => x.GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Simulate GoalToWorkflowFeature filter: drop unknown tools
            var accepted = steps.EnumerateArray()
                .Where(s =>
                {
                    var name = s.GetProperty("toolName").GetString();
                    return !string.IsNullOrWhiteSpace(name)
                           && (allowed.Count == 0 || allowed.Contains(name!));
                })
                .ToList();

            // empty allowlist + empty steps => 0; non-empty allowlist filters
            if (expect.GetProperty("maxSteps").GetInt32() == 0 && expect.GetProperty("minSteps").GetInt32() == 0)
            {
                // either truly empty response, or all steps filtered out
                if (allowed.Count > 0)
                    accepted.Count.Should().Be(0, id);
                else
                    steps.GetArrayLength().Should().Be(0, id);
            }
            else
            {
                accepted.Count.Should().BeInRange(
                    expect.GetProperty("minSteps").GetInt32(),
                    expect.GetProperty("maxSteps").GetInt32(),
                    id);
            }
        }
    }

    [Fact]
    public void Golden_directory_contains_files_for_known_feature_keys()
    {
        var dir = GoldenDir();
        Directory.Exists(dir).Should().BeTrue();
        File.Exists(Path.Combine(dir, "lead.fit_score.json")).Should().BeTrue();
        File.Exists(Path.Combine(dir, "ai_orchestration.goal_to_workflow.json")).Should().BeTrue();
    }

    private static JsonDocument Load(string fileName)
    {
        var path = Path.Combine(GoldenDir(), fileName);
        return JsonDocument.Parse(File.ReadAllText(path));
    }

    private static string GoldenDir()
    {
        // Prefer content-root relative to this test assembly, then walk up to tests/
        var baseDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, "AiQuality", "Golden"),
            Path.Combine(baseDir, "AiQuality", "Golden".Replace('/', Path.DirectorySeparatorChar)),
        }.ToList();

        var dir = new DirectoryInfo(baseDir);
        while (dir is not null)
        {
            candidates.Add(Path.Combine(dir.FullName, "AiQuality", "Golden"));
            candidates.Add(Path.Combine(dir.FullName, "tests", "IESEnterprise.Architecture.Tests", "AiQuality", "Golden"));
            dir = dir.Parent;
        }

        return candidates.FirstOrDefault(Directory.Exists)
               ?? throw new DirectoryNotFoundException("Could not locate AiQuality/Golden test fixtures.");
    }

    private static string StripFence(string text)
    {
        text = text.Trim();
        if (!text.StartsWith("```", StringComparison.Ordinal))
            return text;
        var firstNewline = text.IndexOf('\n');
        var lastFence = text.LastIndexOf("```", StringComparison.Ordinal);
        if (firstNewline > 0 && lastFence > firstNewline)
            return text[(firstNewline + 1)..lastFence].Trim();
        return text;
    }
}
