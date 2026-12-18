using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace HorizonArchive;

/// <summary>Builds a translation template without changing garage data.</summary>
internal static class LanguageTemplate
{
    internal static byte[] Build(IEnumerable<GarageMetadata.Upgrade> upgrades)
    {
        var root = JsonNode.Parse(LocalizationCatalog.EnglishTemplate()) as JsonObject ?? throw new InvalidDataException("Invalid language template.");
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        void Add(string kind, string? reference, string? value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 10000 || reference is null || !Regex.IsMatch(reference, @"\A_&-?[0-9]{1,20}\z")) return;
            string key = "upgrade." + kind + "." + reference[2..];
            if (ambiguous.Contains(key)) return;
            if (values.TryGetValue(key, out string? previous) && previous != value) { values.Remove(key); ambiguous.Add(key); return; }
            values[key] = value;
        }
        foreach (var part in upgrades) { Add("name", part.NameKey, part.NameEnglish); Add("category", part.CategoryKey, part.CategoryEnglish); }
        var options = new JsonSerializerOptions { WriteIndented = true };
        int size = JsonSerializer.SerializeToUtf8Bytes(root, options).Length;
        foreach (var (key, value) in values.OrderBy(pair => pair.Key, StringComparer.Ordinal).Take(Math.Max(0, 20000 - root.Count)))
        {
            if (root.ContainsKey(key)) continue;
            int addition = JsonSerializer.SerializeToUtf8Bytes(key).Length + JsonSerializer.SerializeToUtf8Bytes(value).Length + 8;
            if (size + addition > 2 * 1024 * 1024) continue;
            root[key] = value; size += addition;
        }
        return JsonSerializer.SerializeToUtf8Bytes(root, options);
    }
}
