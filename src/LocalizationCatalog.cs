using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.CldrData.Services;

namespace HorizonArchive;

/// <summary>Embedded and user-supplied catalogues shared by the WPF host and WebView.</summary>
internal sealed class LocalizationCatalog
{
    private static readonly Lazy<LocalizationCatalog> DefaultCatalog = new(LoadEmbedded);
    private static readonly CldrDataProvider PluralData = new();
    private readonly Dictionary<string, Dictionary<string, JsonElement>> catalogs;
    internal static LocalizationCatalog Instance => DefaultCatalog.Value;
    internal IReadOnlyDictionary<string, Dictionary<string, JsonElement>> Catalogs => catalogs;

    internal static byte[] EnglishTemplate()
    {
        using var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("HorizonArchive.WebUI.locales.en.json")
            ?? throw new InvalidDataException("Missing English localization template.");
        using var buffer = new MemoryStream(); source.CopyTo(buffer); return buffer.ToArray();
    }

    private LocalizationCatalog(Dictionary<string, Dictionary<string, JsonElement>> resources) => catalogs = resources;

    internal static LocalizationCatalog FromJson(string english, string russian) => new(new(StringComparer.OrdinalIgnoreCase)
        { ["en"] = Parse(english), ["ru"] = Parse(russian) });
    private static Dictionary<string, JsonElement> Parse(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? throw new InvalidDataException("Empty localization catalogue.");
    private static LocalizationCatalog LoadEmbedded()
    {
        const string prefix = "HorizonArchive.WebUI.locales.", suffix = ".json";
        var assembly = Assembly.GetExecutingAssembly();
        var result = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(suffix, StringComparison.Ordinal)))
        {
            string language = name[prefix.Length..^suffix.Length];
            using var stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException($"Missing localization catalogue: {language}.");
            using var reader = new StreamReader(stream);
            result.Add(language, Parse(reader.ReadToEnd()));
        }
        if (!result.ContainsKey("en")) throw new InvalidDataException("Missing English fallback catalogue.");
        var catalog = new LocalizationCatalog(result);
        string? configured = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
        string dataDir = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive")
            : configured;
        catalog.LoadUserCatalogs(Path.Combine(dataDir, "locales"));
        return catalog;
    }

    // Locale files contain data only; malformed files and unsupported values are ignored.
    internal void LoadUserCatalogs(string directory)
    {
        if (!Directory.Exists(directory)) return;
        string[] files;
        try { files = Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        foreach (string file in files)
        {
            string language = Path.GetFileNameWithoutExtension(file);
            if (!Regex.IsMatch(language, @"^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$")) continue;
            try
            {
                _ = CultureInfo.GetCultureInfo(language);
                if (new FileInfo(file).Length > 2 * 1024 * 1024) continue;
                var entries = Parse(File.ReadAllText(file));
                if (entries.Count > 20000) continue;
                var accepted = entries.Where(pair => ValidEntry(pair.Key, pair.Value)).ToArray();
                if (accepted.Length == 0) continue;
                if (!catalogs.TryGetValue(language, out var target)) catalogs[language] = target = new(StringComparer.Ordinal);
                foreach (var (key, value) in accepted) target[key] = value;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or CultureNotFoundException) { }
        }
    }

    private static bool ValidEntry(string key, JsonElement value)
    {
        if (!Regex.IsMatch(key, @"^[A-Za-z][A-Za-z0-9_.-]{0,159}$") ||
            key.Split('.').Any(part => part is "__proto__" or "prototype" or "constructor")) return false;
        if (value.ValueKind == JsonValueKind.String) return (value.GetString()?.Length ?? 0) <= 10000;
        if (value.ValueKind != JsonValueKind.Object) return false;
        var forms = value.EnumerateObject().ToArray();
        return forms.Length > 0 && forms.All(form =>
            form.Name is "zero" or "one" or "two" or "few" or "many" or "other" &&
            form.Value.ValueKind == JsonValueKind.String && (form.Value.GetString()?.Length ?? 0) <= 10000);
    }
    internal static bool IsUsableUserCatalog(string language, string json)
    {
        if (!Regex.IsMatch(language, @"^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$") || System.Text.Encoding.UTF8.GetByteCount(json) > 2 * 1024 * 1024) return false;
        try
        {
            _ = CultureInfo.GetCultureInfo(language);
            var entries = Parse(json);
            return entries.Count <= 20000 && entries.Any(pair => ValidEntry(pair.Key, pair.Value));
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or CultureNotFoundException) { return false; }
    }
    internal string Text(string key, string language, IReadOnlyDictionary<string, object?>? args = null, decimal? count = null)
    {
        // Native callers normally pass count as a named formatting argument.
        // Make it available to plural selection as well as interpolation.
        if (!count.HasValue && args?.TryGetValue("count", out var rawCount) == true)
            count = rawCount switch
            {
                byte n => n, sbyte n => n, short n => n, ushort n => n,
                int n => n, uint n => n, long n => n, ulong n => n,
                decimal n => n, _ => null
            };
        string locale = catalogs.ContainsKey(language) ? language : language.Split('-')[0];
        if (!catalogs.ContainsKey(locale)) locale = "en";
        if (!TryResolve(catalogs[locale], key, locale, count, out var template) &&
            !TryResolve(catalogs["en"], key, "en", count, out template)) return key;
        var culture = CultureInfo.GetCultureInfo(locale);
        return Regex.Replace(template!, @"\{([A-Za-z][A-Za-z0-9_]*)\}", match =>
        {
            var name = match.Groups[1].Value;
            object? value = name == "count" && count.HasValue ? count.Value : args?.GetValueOrDefault(name);
            return value is null ? match.Value : value is IFormattable formattable ? formattable.ToString(null, culture) ?? "" : value.ToString() ?? "";
        });
    }
    private static bool TryResolve(Dictionary<string, JsonElement> catalog, string key, string locale, decimal? count, out string? value)
    {
        value = null;
        if (!catalog.TryGetValue(key, out var entry)) return false;
        if (entry.ValueKind == JsonValueKind.String) { value = entry.GetString(); return value is not null; }
        if (entry.ValueKind != JsonValueKind.Object || !count.HasValue) return false;
        string form = PluralForm(locale, count.Value);
        if (!entry.TryGetProperty(form, out var selected) && !entry.TryGetProperty("other", out selected)) return false;
        if (selected.ValueKind != JsonValueKind.String) return false;
        value = selected.GetString(); return value is not null;
    }
    private static string PluralForm(string locale, decimal count)
    {
        // CLDR locale data may have a parent without a specific regional entry.
        for (CultureInfo culture = CultureInfo.GetCultureInfo(locale); !culture.Equals(CultureInfo.InvariantCulture); culture = culture.Parent)
        {
            var data = PluralData.GetLocaleData(culture.Name);
            if (data is not null)
            {
                // Match Intl.PluralRules' default maximum of three fractional digits.
                string number = decimal.Round(Math.Abs(count), 3, MidpointRounding.AwayFromZero).ToString("G29", CultureInfo.InvariantCulture);
                return data.GetPluralCategory(new PluralContext(number));
            }
        }
        return "other";
    }
}

/// <summary>Shared native text facade; active language will be bound to settings when the full interface is localized.</summary>
internal static class NativeLocalization
{
    internal static string Language { get; set; } = "ru";
    internal static string Text(string key, params (string Name, object? Value)[] values) =>
        LocalizationCatalog.Instance.Text(key, Language, values.ToDictionary(value => value.Name, value => value.Value));
}
