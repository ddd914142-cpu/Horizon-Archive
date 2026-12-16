using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace HorizonArchive;

/// <summary>Reads selected game-owned upgrade strings without changing the installation.</summary>
internal static class GameLocalization
{
    private static readonly IReadOnlyDictionary<string, string> Archives = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["pt-BR"]="BR", ["zh-CN"]="CHS", ["zh-TW"]="CHT", ["cs"]="CZ", ["de"]="DE", ["da"]="DK", ["el"]="EL", ["en"]="EN", ["es"]="ES", ["fi"]="FI", ["fr"]="FR", ["en-GB"]="GB", ["hu"]="HU", ["it"]="IT", ["ja"]="JP", ["ko"]="KO", ["es-MX"]="MX", ["nl"]="NL", ["nb"]="NO", ["pl"]="PL", ["pt-PT"]="PT", ["ru"]="RU", ["sv"]="SV", ["tr"]="TR"
    };
    internal static IReadOnlyDictionary<string, string> Supported => Archives;
    internal static (string Directory, int Languages, int Strings) ExportAll(string gameRoot, string destination, IEnumerable<GarageMetadata.Upgrade> knownUpgrades)
    {
        var known = knownUpgrades.ToArray();
        string output = Path.Combine(destination, "HorizonArchive-all-game-locales-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        int languages = 0, strings = 0;
        foreach (var (language, code) in Archives)
        {
            string file = Path.Combine(gameRoot, "media", "Stripped", "StringTables", code + ".zip");
            if (!File.Exists(file)) continue;
            using var archive = ZipFile.OpenRead(file);
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (kind, table) in new[] { ("name", "Upgrades.str"), ("category", "UpgradeAreas.str") })
                foreach (var (id, value) in GarageMetadata.ReadStrings(archive, table))
                {
                    if (string.IsNullOrWhiteSpace(value) || value.Length > 10000) continue;
                    result[$"upgrade.{kind}.{id.ToString(CultureInfo.InvariantCulture)}"] = value;
                    if (id > int.MaxValue) result[$"upgrade.{kind}.{unchecked((int)id).ToString(CultureInfo.InvariantCulture)}"] = value;
                }
            foreach (var (key, value) in Read(gameRoot, language, known)) result[key] = value;
            if (result.Count == 0) continue;
            File.WriteAllText(Path.Combine(output, language + ".json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
            languages++; strings += result.Count;
        }
        return (output, languages, strings);
    }
    internal static (string Directory, int Languages, int Strings) Export(string gameRoot, string destination, IEnumerable<GarageMetadata.Upgrade> upgrades)
    {
        var parts = upgrades.ToArray();
        string output = Path.Combine(destination, "HorizonArchive-game-locales-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        int languages = 0, strings = 0;
        foreach (var language in Archives.Keys)
        {
            var entries = Read(gameRoot, language, parts);
            if (entries.Count == 0) continue;
            File.WriteAllText(Path.Combine(output, language + ".json"), JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
            languages++; strings += entries.Count;
        }
        return (output, languages, strings);
    }
    internal static Dictionary<string, string> Read(string gameRoot, string language, IEnumerable<GarageMetadata.Upgrade> upgrades)
    {
        if (!Archives.TryGetValue(language, out var code)) return new(StringComparer.Ordinal);
        string file = Path.Combine(gameRoot, "media", "Stripped", "StringTables", code + ".zip");
        if (!File.Exists(file)) return new(StringComparer.Ordinal);
        using var archive = ZipFile.OpenRead(file);
        var names = GarageMetadata.ReadStrings(archive, "Upgrades.str");
        var categories = GarageMetadata.ReadStrings(archive, "UpgradeAreas.str");
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string kind, string? reference, Dictionary<uint, string> table)
        {
            if (reference is null || !reference.StartsWith("_&", StringComparison.Ordinal)) return;
            string number = reference[2..]; uint key;
            if (ulong.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong u)) key = unchecked((uint)u);
            else if (long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long s)) key = unchecked((uint)s);
            else return;
            if (table.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value) && value.Length <= 10000)
                result["upgrade." + kind + "." + number] = value;
        }
        foreach (var part in upgrades) { Add("name", part.NameKey, names); Add("category", part.CategoryKey, categories); }
        return result;
    }
}
