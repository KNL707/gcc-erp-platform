using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace IESEnterprise.AiOrchestration.Infrastructure.Messaging;

/// <summary>
/// P2-03: resolves entity IDs in later step args from earlier step ResultJson.
/// Supports:
/// - Empty / Guid.Empty / null GUID properties filled from prior outputs by property name
/// - Placeholders {{stepN.propertyName}} and {{propertyName}} (case-insensitive property match)
/// </summary>
internal static partial class WorkflowStepIdResolver
{
    private static readonly HashSet<string> IdLikePropertyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "id", "leadId", "accountId", "contactId", "opportunityId", "quoteId",
        "productId", "priceBookId", "campaignId", "templateId", "activityId",
        "bundleId", "productBundleId", "territoryId"
    };

    /// <summary>Merge Guid-like values from a step result into the running bag.</summary>
    public static void IngestResult(Dictionary<string, Guid> bag, int sequenceOrder, string? resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson))
            return;

        try
        {
            using var doc = JsonDocument.Parse(resultJson);
            CollectGuids(doc.RootElement, bag, sequenceOrder, pathPrefix: null);
        }
        catch (JsonException)
        {
            // ignore unparseable results
        }
    }

    /// <summary>Rewrite argsJson using the bag and optional {{...}} placeholders.</summary>
    public static string ResolveArgs(string? argsJson, Dictionary<string, Guid> bag)
    {
        if (string.IsNullOrWhiteSpace(argsJson))
            return "{}";

        var text = argsJson;

        // 1) Explicit placeholders: {{step2.leadId}} or {{leadId}}
        text = PlaceholderRegex().Replace(text, m =>
        {
            var token = m.Groups[1].Value.Trim();
            if (bag.TryGetValue(token, out var byExact))
                return byExact.ToString("D");

            // stepN.prop → try prop and stepN.prop keys
            var dot = token.IndexOf('.');
            if (dot > 0)
            {
                var prop = token[(dot + 1)..];
                if (bag.TryGetValue(prop, out var byProp))
                    return byProp.ToString("D");
                if (bag.TryGetValue(token, out var byStep))
                    return byStep.ToString("D");
            }

            return m.Value; // leave unresolved
        });

        // 2) Fill empty / Guid.Empty id-like properties from the bag
        try
        {
            var node = JsonNode.Parse(text);
            if (node is JsonObject obj)
            {
                FillEmptyGuids(obj, bag);
                return obj.ToJsonString();
            }
        }
        catch (JsonException)
        {
            return text;
        }

        return text;
    }

    private static void FillEmptyGuids(JsonObject obj, Dictionary<string, Guid> bag)
    {
        foreach (var prop in obj.ToList())
        {
            if (prop.Value is JsonObject child)
            {
                FillEmptyGuids(child, bag);
                continue;
            }

            if (!IdLikePropertyNames.Contains(prop.Key))
                continue;

            var needsFill = prop.Value is null
                || (prop.Value is JsonValue jv && IsEmptyGuidValue(jv));

            if (!needsFill)
                continue;

            if (bag.TryGetValue(prop.Key, out var id))
                obj[prop.Key] = id.ToString("D");
            else if (bag.TryGetValue("id", out var lastId))
                obj[prop.Key] = lastId.ToString("D");
        }
    }

    private static bool IsEmptyGuidValue(JsonValue jv)
    {
        if (jv.TryGetValue<string>(out var s))
        {
            if (string.IsNullOrWhiteSpace(s))
                return true;
            return Guid.TryParse(s, out var g) && g == Guid.Empty;
        }

        return false;
    }

    private static void CollectGuids(
        JsonElement el,
        Dictionary<string, Guid> bag,
        int sequenceOrder,
        string? pathPrefix)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in el.EnumerateObject())
                {
                    var key = pathPrefix is null ? p.Name : $"{pathPrefix}.{p.Name}";
                    if (p.Value.ValueKind == JsonValueKind.String
                        && Guid.TryParse(p.Value.GetString(), out var g)
                        && g != Guid.Empty)
                    {
                        // Latest write wins for simple property name
                        bag[p.Name] = g;
                        bag[$"step{sequenceOrder}.{p.Name}"] = g;
                        bag[key] = g;
                        if (IdLikePropertyNames.Contains(p.Name) || p.Name.Equals("id", StringComparison.OrdinalIgnoreCase))
                            bag["id"] = g; // most recent entity id
                    }
                    else
                    {
                        CollectGuids(p.Value, bag, sequenceOrder, key);
                    }
                }
                break;

            case JsonValueKind.Array:
                // Prefer first element's id for list tools (e.g. list leads → use first)
                var idx = 0;
                foreach (var item in el.EnumerateArray())
                {
                    CollectGuids(item, bag, sequenceOrder, pathPrefix is null ? $"[{idx}]" : $"{pathPrefix}[{idx}]");
                    idx++;
                    if (idx >= 1 && pathPrefix is null)
                        break; // only first row for top-level arrays
                }
                break;
        }
    }

    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_.]+)\s*\}\}", RegexOptions.Compiled)]
    private static partial Regex PlaceholderRegex();
}
