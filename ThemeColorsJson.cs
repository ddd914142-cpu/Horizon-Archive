using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HorizonArchive;

/// <summary>Portable, data-only color themes; media is carried by .hatheme packages.</summary>
internal static class ThemeColorsJson
{
    private sealed record Document(string Format, int Version, string Name, string BasePreset, Dictionary<string, string> Palette);
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, WriteIndented = true, MaxDepth = 16 };
    internal static string Export(UserThemeStore.Theme theme)
    {
        Validate(theme.Name, theme.BasePreset, theme.Overrides);
        return JsonSerializer.Serialize(new Document("HorizonArchiveColors", 1, theme.Name, theme.BasePreset, theme.Overrides), Json);
    }
    internal static UserThemeStore.Theme Import(string text)
    {
        if (text is null || text.Length > 128 * 1024) throw new InvalidDataException("Invalid theme JSON size.");
        var doc = JsonSerializer.Deserialize<Document>(text, Json) ?? throw new InvalidDataException("Empty theme JSON.");
        if (doc.Format != "HorizonArchiveColors" || doc.Version != 1) throw new InvalidDataException("Unsupported theme JSON format.");
        Validate(doc.Name, doc.BasePreset, doc.Palette);
        return new UserThemeStore.Theme { Id = Guid.NewGuid().ToString(), Name = doc.Name, BasePreset = doc.BasePreset, Overrides = new(doc.Palette, StringComparer.Ordinal) };
    }
    private static void Validate(string? name, string? preset, Dictionary<string, string>? palette)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || !AppSettings.IsThemeAvailable(preset)) throw new InvalidDataException("Invalid theme JSON metadata.");
        ThemePackage.ValidatePalette(palette);
    }
}
