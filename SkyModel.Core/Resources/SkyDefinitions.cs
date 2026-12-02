using System.Text.Json;
using SkyModel.Core.Assets;
using SkyModel.Core.Clients;

namespace SkyModel.Core.Resources;

/// <summary>Merge regional field patches without discarding inherited mesh, icon or material fields.</summary>
internal static class SkyDefinitions
{
    internal static List<JsonElement> Load(ISkyAssetSource source, string table)
    {
        var rows = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var suffix in source.Kind == SkyClientKind.Netease ? new[] { "", "_Netease" } : new[] { "" })
        {
            var path = $"initial/Data/Resources/{table}{suffix}.json";
            if (!source.TryGetFile(path, out _)) continue;
            try
            {
                using var doc = JsonDocument.Parse(source.ReadAllText(path));
                if (doc.RootElement.ValueKind != JsonValueKind.Array) continue;
                foreach (var row in doc.RootElement.EnumerateArray())
                {
                    if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("name", out var key)
                        || key.ValueKind != JsonValueKind.String || key.GetString() is not { Length: > 0 } name) continue;
                    if (!rows.TryGetValue(name, out var existing)) { rows[name] = row.Clone(); continue; }
                    var fields = existing.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
                    foreach (var field in row.EnumerateObject()) fields[field.Name] = field.Value;
                    rows[name] = JsonSerializer.SerializeToElement(fields);
                }
            }
            catch (JsonException) { /* Keep usable definitions from the other bank. */ }
        }
        return [.. rows.Values];
    }
}
