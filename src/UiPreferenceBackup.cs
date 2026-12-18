using System.IO;
using System.Text.Json;

namespace HorizonArchive;

/// <summary>Validates the portable subset of the WebView's preferences, never its cache.</summary>
internal static class UiPreferenceBackup
{
    private static readonly HashSet<string> CatalogFilters = new(StringComparer.Ordinal) { "search", "make-filter", "class-filter", "country-filter", "type-filter", "tag-filter", "garage-filter", "year-from", "year-to" };
    private static readonly HashSet<string> GarageFilters = new(StringComparer.Ordinal) { "garage-search", "garage-make-filter", "garage-class-filter", "garage-country-filter", "garage-type-filter", "garage-tag-filter", "garage-duplicates-filter", "garage-year-from", "garage-year-to" };
    private static readonly HashSet<string> SortKeys = new(StringComparer.Ordinal) { "make", "year", "model", "class", "pi" };

    internal static void Validate(string json)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(json) > 1024 * 1024) throw new InvalidDataException("UI preferences exceed backup limit.");
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        var root = Properties(document.RootElement, ["version", "filters", "sorting", "scroll", "radarReference"]);
        if (!root.TryGetValue("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int n) || n != 1) throw new InvalidDataException("Unsupported UI preferences version.");
        if (root.TryGetValue("filters", out var filters))
            foreach (var (section, values) in Properties(filters, ["catalog", "garage"]))
                foreach (var (_, value) in Properties(values, section == "catalog" ? CatalogFilters : GarageFilters))
                    if (value.ValueKind != JsonValueKind.String || value.GetString()!.Length > 256) throw new InvalidDataException("Invalid filter preference.");
        if (root.TryGetValue("sorting", out var sorting))
            foreach (var (_, sort) in Properties(sorting, ["catalog", "garage"]))
            {
                var fields = Properties(sort, ["key", "ascending"]);
                if (fields.Count != 2 || !fields.TryGetValue("key", out var key) || key.ValueKind != JsonValueKind.String || !SortKeys.Contains(key.GetString()!) || !fields.TryGetValue("ascending", out var ascending) || ascending.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw new InvalidDataException("Invalid sorting preference.");
            }
        if (root.TryGetValue("scroll", out var scroll))
            foreach (var (_, value) in Properties(scroll, ["catalog", "garage", "catalogTable", "garageTable", "catalogTableX", "garageTableX"]))
                if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out double position) || !double.IsFinite(position) || position < 0 || position > 10000000) throw new InvalidDataException("Invalid scroll preference.");
        if (root.TryGetValue("radarReference", out var reference) &&
            (reference.ValueKind != JsonValueKind.Array || reference.GetArrayLength() != 2 || reference.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String || item.GetString()!.Length is 0 or > 100)))
            throw new InvalidDataException("Invalid radar reference.");
    }

    private static Dictionary<string, JsonElement> Properties(JsonElement element, IEnumerable<string> allowed)
    {
        if (element.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Invalid UI preferences object.");
        var names = allowed.ToHashSet(StringComparer.Ordinal); var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
            if (!names.Contains(property.Name) || !result.TryAdd(property.Name, property.Value)) throw new InvalidDataException("Unknown or duplicate UI preference.");
        return result;
    }
}
