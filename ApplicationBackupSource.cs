using System.IO;
using System.Text;
using System.Text.Json;

namespace HorizonArchive;

/// <summary>Collects explicit application-owned backup data; never enumerates the game or WebView cache.</summary>
internal static class ApplicationBackupSource
{
    internal static IReadOnlyList<ApplicationBackup.Input> Collect(StateStore.State state, AppSettings.Settings settings, string? uiPreferencesJson = null)
    {
        var themes = UserThemeStore.Read(); var backgrounds = BackgroundLibrary.Read();
        var inputs = new List<ApplicationBackup.Input>();
        void Bytes(string name, byte[] data) => inputs.Add(new(name, () => new MemoryStream(data, writable: false)));
        Bytes("garage.json", Encoding.UTF8.GetBytes(StateStore.ExportBackup(state)));
        Bytes("settings.json", Encoding.UTF8.GetBytes(SettingsTransfer.Export(settings)));
        Bytes("themes.json", JsonSerializer.SerializeToUtf8Bytes(themes));
        Bytes("backgrounds.json", JsonSerializer.SerializeToUtf8Bytes(backgrounds));
        if (uiPreferencesJson is not null)
        {
            UiPreferenceBackup.Validate(uiPreferencesJson);
            byte[] data = Encoding.UTF8.GetBytes(uiPreferencesJson);
            Bytes("ui-preferences.json", data);
        }
        static void CheckNotLink(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Backup source is a link.");
        }
        void FileInput(string name, string path)
        {
            CheckNotLink(path);
            inputs.Add(new(name, () =>
            {
                CheckNotLink(path);
                return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.SequentialScan);
            }));
        }
        if (backgrounds.Items.Count > 0) CheckNotLink(BackgroundLibrary.AssetsDirectory);
        foreach (var item in backgrounds.Items)
        {
            string path = BackgroundLibrary.AssetPath(item);
            FileInput("media/" + Guid.Parse(item.Id).ToString("N") + item.Extension, path);
        }
        string catalog = Path.Combine(AppSettings.DataDirectory, "catalog.json");
        if (File.Exists(catalog)) FileInput("catalog.json", catalog);
        string localeDir = Path.Combine(AppSettings.DataDirectory, "locales");
        if (Directory.Exists(localeDir))
        {
            CheckNotLink(localeDir);
            foreach (string file in Directory.EnumerateFiles(localeDir, "*.json", SearchOption.TopDirectoryOnly))
            {
                string name = "locales/" + Path.GetFileNameWithoutExtension(file) + ".json";
                if (ApplicationBackup.IsAllowedName(name)) FileInput(name, file);
            }
        }
        return inputs;
    }
}
