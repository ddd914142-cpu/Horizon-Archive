using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HorizonArchive;

/// <summary>Versioned settings exchange; does not include garage, media or machine paths.</summary>
internal static class SettingsTransfer
{
    private sealed record Document(string Format, int Version, AppSettings.Settings Settings);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, MaxDepth = 32, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    internal static string Export(AppSettings.Settings current)
    {
        AppSettings.Validate(current);
        var copy = JsonSerializer.Deserialize<AppSettings.Settings>(JsonSerializer.Serialize(current)) ?? throw new InvalidDataException("Invalid settings.");
        copy.GameDirectory = null;
        copy.ProfilePath = null;
        copy.AutoBackupDirectory = null;
        return JsonSerializer.Serialize(new Document("HorizonArchiveSettings", 1, copy), Json);
    }
    internal static AppSettings.Settings Prepare(string text, AppSettings.Settings current, Func<string?, bool>? languageAvailable = null)
    {
        if (text is null || text.Length > 1024 * 1024) throw new InvalidDataException("Invalid settings file size.");
        using var parsed = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 });
        if (parsed.RootElement.ValueKind != JsonValueKind.Object || !parsed.RootElement.TryGetProperty("Settings", out var raw) || raw.ValueKind != JsonValueKind.Object || !raw.TryGetProperty("SchemaVersion", out _)) throw new InvalidDataException("Incomplete settings file.");
        var doc = JsonSerializer.Deserialize<Document>(text, Json) ?? throw new InvalidDataException("Empty settings file.");
        if (doc.Format != "HorizonArchiveSettings" || doc.Version != 1 || doc.Settings is null || doc.Settings.SchemaVersion != 1) throw new InvalidDataException("Unsupported settings file.");
        var result = doc.Settings;
        // A path from another computer should never replace the locally selected game directory.
        result.GameDirectory = current.GameDirectory;
        result.ProfilePath = current.ProfilePath;
        result.AutoBackupDirectory = current.AutoBackupDirectory;
        if (current.Extra is not null)
        {
            result.Extra ??= new();
            foreach (var (key, value) in current.Extra) result.Extra.TryAdd(key, value);
        }
        static Dictionary<string, JsonElement>? Merge(Dictionary<string, JsonElement>? incoming, Dictionary<string, JsonElement>? existing)
        {
            if (existing is null) return incoming;
            incoming ??= new(); foreach (var (key, value) in existing) incoming.TryAdd(key, value); return incoming;
        }
        if (result.Background is not null) result.Background.Extra = Merge(result.Background.Extra, current.Background?.Extra);
        if (result.CarPreview is not null) result.CarPreview.Extra = Merge(result.CarPreview.Extra, current.CarPreview?.Extra);
        if (result.PartPreview is not null) result.PartPreview.Extra = Merge(result.PartPreview.Extra, current.PartPreview?.Extra);
        if (result.Units is not null) result.Units.Extra = Merge(result.Units.Extra, current.Units?.Extra);
        AppSettings.Validate(result, languageAvailable);
        return result;
    }
}
