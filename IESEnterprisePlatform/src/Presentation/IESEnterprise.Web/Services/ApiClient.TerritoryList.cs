using System.Net.Http.Json;
using System.Text.Json;

namespace IESEnterprise.Web.Services;

/// <summary>
/// Territory list with explicit JSON id mapping (territoryId OR id).
/// Avoids empty Guid when ApiClient SalesTerritoryDto property names drift from API.
/// </summary>
public sealed partial class ApiClient
{
    public async Task<IReadOnlyList<TerritoryListItem>?> ListTerritoryItemsAsync(
        Guid tenantId,
        Guid businessUnitId,
        CancellationToken ct = default)
    {
        var url = $"/api/sales/territories?tenantId={tenantId}&businessUnitId={businessUnitId}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            return Array.Empty<TerritoryListItem>();

        var list = new List<TerritoryListItem>();
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            var id = ReadGuid(el, "territoryId", "TerritoryId", "id", "Id");
            var name = ReadString(el, "name", "Name") ?? string.Empty;
            var type = ReadString(el, "type", "Type", "territoryType", "TerritoryType") ?? string.Empty;
            var isActive = ReadBool(el, "isActive", "IsActive") ?? true;
            var repCount = ReadInt(el, "repCount", "RepCount") ?? 0;
            if (id == Guid.Empty)
                continue;
            list.Add(new TerritoryListItem(id, name, type, isActive, repCount));
        }

        return list;
    }

    private static Guid ReadGuid(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String
                && Guid.TryParse(p.GetString(), out var g))
                return g;
            if (el.TryGetProperty(name, out p) && p.ValueKind != JsonValueKind.Null
                && p.TryGetGuid(out var g2))
                return g2;
        }
        return Guid.Empty;
    }

    private static string? ReadString(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String)
                return p.GetString();
        }
        return null;
    }

    private static bool? ReadBool(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.TryGetProperty(name, out var p) && (p.ValueKind == JsonValueKind.True || p.ValueKind == JsonValueKind.False))
                return p.GetBoolean();
        }
        return null;
    }

    private static int? ReadInt(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.TryGetProperty(name, out var p) && p.TryGetInt32(out var n))
                return n;
        }
        return null;
    }
}

public sealed record TerritoryListItem(
    Guid Id,
    string Name,
    string Type,
    bool IsActive,
    int RepCount);
