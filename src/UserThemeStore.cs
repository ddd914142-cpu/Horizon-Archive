using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HorizonArchive;

/// <summary>Versioned, atomic, per-user library; malformed existing files are never overwritten.</summary>
internal static class UserThemeStore
{
    internal sealed class Theme
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string BasePreset { get; set; } = "horizon";
        public Dictionary<string, string> Overrides { get; set; } = new(StringComparer.Ordinal);
        public string? BackgroundId { get; set; }
        public ThemePackage.Appearance? Appearance { get; set; }
        [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
    }
    internal sealed class Library
    {
        public int Version { get; set; } = 1;
        public List<Theme> Themes { get; set; } = new();
        [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
    }
    private const int SizeLimit = 5 * 1024 * 1024;
    private static string DirectoryPath => Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive");
    private static string PathName => Path.Combine(DirectoryPath, "custom-themes.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, MaxDepth = 32 };
    internal static Library Read()
    {
        if (!File.Exists(PathName)) return new Library();
        if (new FileInfo(PathName).Length > SizeLimit) throw new InvalidDataException("Theme library is too large.");
        var library = JsonSerializer.Deserialize<Library>(File.ReadAllText(PathName), Json) ?? throw new InvalidDataException("Empty theme library.");
        Validate(library); return library;
    }
    internal static void Save(Library library)
    {
        Validate(library);
        // A broken or newer file may contain irreplaceable user work; never replace it implicitly.
        if (File.Exists(PathName)) _ = Read();
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(library, Json);
        if (bytes.Length > SizeLimit) throw new InvalidDataException("Theme library is too large.");
        Directory.CreateDirectory(DirectoryPath);
        string temporary = Path.Combine(DirectoryPath, "custom-themes-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(temporary, bytes);
            if (File.Exists(PathName)) File.Replace(temporary, PathName, null);
            else File.Move(temporary, PathName);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    internal static Library Upsert(Theme theme)
    {
        var library = Read();
        if (!Guid.TryParse(theme.Id, out var id)) throw new InvalidDataException("Invalid custom theme ID.");
        int index = library.Themes.FindIndex(existing => Guid.TryParse(existing.Id, out var candidate) && candidate == id);
        if (index >= 0)
        {
            // Preserve fields owned by a newer version while replacing explicitly editable data.
            theme.Extra = library.Themes[index].Extra;
            // Existing editors do not yet edit theme media; do not erase it on rename or palette save.
            theme.BackgroundId = library.Themes[index].BackgroundId;
            theme.Appearance = library.Themes[index].Appearance;
            library.Themes[index] = theme;
        }
        else library.Themes.Add(theme);
        Save(library); return library;
    }
    internal static Library Delete(string value)
    {
        if (!Guid.TryParse(value, out var id)) throw new InvalidDataException("Invalid custom theme ID.");
        var library = Read();
        int index = library.Themes.FindIndex(theme => Guid.TryParse(theme.Id, out var candidate) && candidate == id);
        if (index < 0) throw new InvalidDataException("Custom theme not found.");
        library.Themes.RemoveAt(index); Save(library); return library;
    }
    internal static Library UpdateBackground(string value, AppSettings.Settings settings)
    {
        if (!Guid.TryParse(value, out var id)) throw new InvalidDataException("Invalid custom theme ID.");
        var library = Read();
        var theme = library.Themes.FirstOrDefault(item => Guid.TryParse(item.Id, out var candidate) && candidate == id)
            ?? throw new InvalidDataException("Custom theme not found.");
        theme.BackgroundId = settings.BackgroundId;
        theme.Appearance = ThemePackageTransfer.FromBackgroundOptions(settings.Background, settings.CarPreview, settings.PartPreview, settings.SolidBackgroundColor);
        Save(library); return library;
    }
    internal static void Validate(Library library)
    {
        if (library is null || library.Version != 1 || library.Themes is null || library.Themes.Count > 100) throw new InvalidDataException("Unsupported theme library.");
        var ids = new HashSet<Guid>();
        foreach (var theme in library.Themes)
        {
            if (theme is null || !Guid.TryParse(theme.Id, out var id) || id == Guid.Empty || !ids.Add(id) || string.IsNullOrWhiteSpace(theme.Name) || theme.Name.Length > 120 || !AppSettings.IsThemeAvailable(theme.BasePreset)) throw new InvalidDataException("Invalid custom theme.");
            ThemePackage.ValidatePalette(theme.Overrides);
            if (theme.BackgroundId is not null && (!Guid.TryParse(theme.BackgroundId, out var background) || background == Guid.Empty)) throw new InvalidDataException("Invalid theme background identifier.");
            if (theme.Appearance is not null) ThemePackage.ValidateAppearance(theme.Appearance);
            if (theme.BackgroundId is not null && theme.Appearance?.SolidColor is not null) throw new InvalidDataException("Theme background modes conflict.");
        }
    }
}
