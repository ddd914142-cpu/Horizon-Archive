using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace HorizonArchive;

/// <summary>Semantically checks a verified archive without modifying any files.</summary>
internal static class ApplicationBackupInspection
{
    internal sealed record Result(ApplicationBackup.Manifest Manifest, StateStore.State Garage, AppSettings.Settings Settings, UserThemeStore.Library Themes, BackgroundLibrary.Library Backgrounds);
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static Result Inspect(Stream input, AppSettings.Settings current)
    {
        if (!input.CanSeek) throw new InvalidDataException("Backup stream must be seekable.");
        long start = input.Position; var manifest = ApplicationBackup.Verify(input); input.Position = start;
        using var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        string Text(string name, int maximum)
        {
            var entry = zip.GetEntry(name) ?? throw new InvalidDataException("Missing backup data.");
            if (entry.Length > maximum) throw new InvalidDataException("Backup data is too large.");
            using var source = entry.Open(); using var buffer = new MemoryStream(); byte[] block = new byte[8192];
            for (int count; (count = source.Read(block, 0, block.Length)) != 0;)
            { if (buffer.Length + count > maximum) throw new InvalidDataException("Backup data is too large."); buffer.Write(block, 0, count); }
            try { return StrictUtf8.GetString(buffer.ToArray()); }
            catch (DecoderFallbackException ex) { throw new InvalidDataException("Backup contains invalid UTF-8.", ex); }
        }
        T Parse<T>(string name, int max) => JsonSerializer.Deserialize<T>(Text(name, max), new JsonSerializerOptions { MaxDepth = 32 }) ?? throw new InvalidDataException("Empty backup data.");
        var garage = StateStore.ImportBackup(Text("garage.json", 64 * 1024 * 1024));
        var themes = Parse<UserThemeStore.Library>("themes.json", 5 * 1024 * 1024); UserThemeStore.Validate(themes);
        var backgrounds = Parse<BackgroundLibrary.Library>("backgrounds.json", 64 * 1024 * 1024); BackgroundLibrary.Validate(backgrounds);
        bool LanguageAvailable(string? language)
        {
            if (language is null) return false;
            if (language.Equals("ru", StringComparison.OrdinalIgnoreCase) || language.Equals("en", StringComparison.OrdinalIgnoreCase)) return true;
            string? name = manifest.Entries.Select(x => x.Name).FirstOrDefault(n => n.StartsWith("locales/", StringComparison.Ordinal) && Path.GetFileNameWithoutExtension(n).Equals(language, StringComparison.OrdinalIgnoreCase));
            return name is not null && LocalizationCatalog.IsUsableUserCatalog(language, Text(name, 2 * 1024 * 1024));
        }
        var settings = SettingsTransfer.Prepare(Text("settings.json", 1024 * 1024), current, LanguageAvailable);
        if (settings.Theme.StartsWith("custom:", StringComparison.Ordinal))
        {
            Guid id = Guid.Parse(settings.Theme[7..]);
            if (!themes.Themes.Any(t => Guid.Parse(t.Id) == id)) throw new InvalidDataException("Selected theme is missing from backup.");
        }
        var backgroundIds = backgrounds.Items.Select(x => Guid.Parse(x.Id)).ToHashSet();
        if (settings.BackgroundId is not null && !backgroundIds.Contains(Guid.Parse(settings.BackgroundId))) throw new InvalidDataException("Selected background is missing from backup.");
        if (settings.SharedThemeBackground?.BackgroundId is { } sharedId && !backgroundIds.Contains(Guid.Parse(sharedId))) throw new InvalidDataException("Shared background is missing from backup.");
        if (themes.Themes.Any(t => t.BackgroundId is not null && !backgroundIds.Contains(Guid.Parse(t.BackgroundId)))) throw new InvalidDataException("Theme background is missing from backup.");
        var expectedMedia = backgrounds.Items.ToDictionary(x => "media/" + Guid.Parse(x.Id).ToString("N") + x.Extension, StringComparer.Ordinal);
        var actualMedia = manifest.Entries.Where(x => x.Name.StartsWith("media/", StringComparison.Ordinal)).Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        if (!actualMedia.SetEquals(expectedMedia.Keys)) throw new InvalidDataException("Background files do not match the library.");
        foreach (var (name, item) in expectedMedia)
        {
            using var source = zip.GetEntry(name)!.Open(); byte[] header = new byte[64]; int used = 0, count;
            while (used < header.Length && (count = source.Read(header, used, header.Length - used)) != 0) used += count;
            if (!ThemePackage.MediaHeaderMatches("background" + item.Extension, header.AsSpan(0, used))) throw new InvalidDataException("Background file format does not match its extension.");
        }
        if (zip.GetEntry("catalog.json") is not null) _ = CatalogStore.ParseStored(Text("catalog.json", 16 * 1024 * 1024));
        if (zip.GetEntry("ui-preferences.json") is not null)
        {
            UiPreferenceBackup.Validate(Text("ui-preferences.json", 1024 * 1024));
        }
        return new(manifest, garage, settings, themes, backgrounds);
    }
}
