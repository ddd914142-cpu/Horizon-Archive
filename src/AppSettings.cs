using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HorizonArchive;

/// <summary>Versioned per-user settings. Unknown fields are retained for forward compatibility.</summary>
internal static class AppSettings
{
    internal sealed class PreviewBackground
    {
        public string Mode { get; set; } = "white";
        public string Color { get; set; } = "#ffffff";
        [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
    }
    internal sealed class BackgroundOptions
    {
        public string Fit { get; set; } = "cover";
        public double PositionX { get; set; } = 50;
        public double PositionY { get; set; } = 50;
        public double Scale { get; set; } = 1;
        public double Opacity { get; set; } = 1;
        public double Dim { get; set; } = 0;
        public string DimColor { get; set; } = "#000000";
        public double Blur { get; set; } = 0;
        public double Brightness { get; set; } = 100;
        public double Saturation { get; set; } = 100;
        public double SurfaceOpacity { get; set; } = 1;
        public double SurfaceBlur { get; set; }
        public double? PanelOpacity { get; set; }
        public double? CardOpacity { get; set; }
        public double? TableOpacity { get; set; }
        public double? NavigationOpacity { get; set; }
        public double? DialogOpacity { get; set; }
        public bool VideoMuted { get; set; } = true;
        public bool VideoLoop { get; set; } = true;
        public double VideoVolume { get; set; } = .5;
        public double VideoSpeed { get; set; } = 1;
        public bool VideoPauseUnfocused { get; set; } = false;
        [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
    }
    internal sealed class Settings
    {
        public int SchemaVersion { get; set; } = 1;
        public bool RememberWindow { get; set; } = true;
        public bool MinimizeToTray { get; set; }
        public string CloseAction { get; set; } = "exit";
        public SavedWindowPlacement? WindowPlacement { get; set; }
        public string? GameDirectory { get; set; }
        public string? ProfilePath { get; set; }
        public double ZoomFactor { get; set; } = 1;
        public string StartupTab { get; set; } = "catalog";
        public string LastTab { get; set; } = "catalog";
        public string CatalogView { get; set; } = "table";
        public string GarageView { get; set; } = "table";
        public bool RememberViews { get; set; }
        public bool RememberFilters { get; set; }
        public bool RememberSorting { get; set; }
        public bool RememberScroll { get; set; }
        public bool GroupGarageModels { get; set; }
        public TableColumnConfig CatalogColumns { get; set; } = new();
        public TableColumnConfig GarageColumns { get; set; } = new();
        public bool AutoRefreshGarageOnStartup { get; set; }
        public bool WatchGarageChanges { get; set; }
        public string AutoUpdateCatalog { get; set; } = "off";
        public bool AutoBackupEnabled { get; set; }
        public int AutoBackupCount { get; set; } = 5;
        public string? AutoBackupDirectory { get; set; }
        public string Density { get; set; } = "standard";
        public string TextSize { get; set; } = "standard";
        public string CornerStyle { get; set; } = "standard";
        public bool InterfaceAnimations { get; set; } = true;
        public bool ShowZoomNotice { get; set; } = true;
        public string LengthUnit { get; set; } = "original";
        public UnitPreferences Units { get; set; } = new();
        public Dictionary<string, ShortcutBindings.Binding?> Shortcuts { get; set; } = new();
        public string? LastCatalogView { get; set; }
        public string? LastGarageView { get; set; }
        public string? CardColumns { get; set; }
        public bool ShowLiveries { get; set; } = true;
        public bool ShowUpgradeImages { get; set; } = true;
        public bool RadarShowScale { get; set; } = true;
        public bool RadarHighlightBest { get; set; } = true;
        public bool RadarShowStock { get; set; } = true;
        public bool RadarRememberReference { get; set; }
        public string RadarFill { get; set; } = "auto";
        public double RadarFillOpacity { get; set; } = .10;
        public double RadarLineWidth { get; set; } = 2;
        public bool ResourceSaving { get; set; }
        public string Language { get; set; } = "ru";
        public string Theme { get; set; } = "horizon";
        public string ThemeBackgroundMode { get; set; } = "theme";
        public string? BackgroundId { get; set; }
        public string? SolidBackgroundColor { get; set; }
        public BackgroundOptions Background { get; set; } = new();
        public ThemeBackgroundState.Snapshot? SharedThemeBackground { get; set; }
        public PreviewBackground CarPreview { get; set; } = new();
        public PreviewBackground PartPreview { get; set; } = new();
        [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
    }
    internal static string DataDirectory => Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive");
    private static string PathName => Path.Combine(DataDirectory, "settings.json");
    internal static string WebProfileDirectory => Path.Combine(Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive"), "web-app");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    internal static bool IsLanguageAvailable(string? language) => !string.IsNullOrWhiteSpace(language) && LocalizationCatalog.Instance.Catalogs.ContainsKey(language);
    internal static bool IsProfilePathValid(string? path) => path is null || (path.Length is > 0 and <= 32767 && !path.Contains('\0') && Path.IsPathFullyQualified(path));
    internal static bool IsThemeAvailable(string? theme) => theme is "horizon" or "midnight" or "carbon" or "daylight" or "neon" or "monochrome";
    internal static bool IsThemeReference(string? theme) => IsThemeAvailable(theme) ||
        (theme is not null && theme.StartsWith("custom:", StringComparison.Ordinal) && Guid.TryParse(theme[7..], out var id) && id != Guid.Empty);
    internal static bool IsPreviewBackgroundValid(PreviewBackground? value) => value is not null &&
        (value.Mode is "white" or "light" or "gray" or "dark" or "theme" or "transparent" or "custom") &&
        value.Color is { Length: 7 } color && color[0] == '#' && color.AsSpan(1).ToString().All(Uri.IsHexDigit);
    internal static bool IsCardColumnsValid(string? value) => value is null or "auto" or "2" or "3" or "4" or "5" or "6" or "7" or "8";
    internal static bool IsDensityValid(string? value) => value is "compact" or "standard" or "spacious";
    internal static bool IsTextSizeValid(string? value) => value is "small" or "standard" or "large";
    internal static bool IsCornerStyleValid(string? value) => value is "small" or "standard" or "large";
    internal static bool IsLengthUnitValid(string? value) => value is "original" or "mm" or "cm" or "in";
    internal static bool IsSolidBackgroundValid(string? value) => value is null || value.Length == 7 && value[0] == '#' && value.AsSpan(1).ToString().All(Uri.IsHexDigit);
    internal static bool IsRadarStyleValid(string? fill, double opacity, double width) =>
        (fill is "auto" or "always" or "never") && double.IsFinite(opacity) && opacity >= 0 && opacity <= .4 && double.IsFinite(width) && width >= 1 && width <= 5;
    internal static bool IsBackgroundValid(BackgroundOptions? value)
    {
        static bool InRange(double number, double max) => double.IsFinite(number) && number >= 0 && number <= max;
        static bool OptionalOpacity(double? number) => number is null || InRange(number.Value, 1);
        return value is not null && (value.Fit is "cover" or "contain" or "stretch" or "original" or "repeat") &&
            InRange(value.PositionX, 100) && InRange(value.PositionY, 100) && double.IsFinite(value.Scale) && value.Scale >= .25 && value.Scale <= 3 && InRange(value.Opacity, 1) && value.DimColor is not null && IsSolidBackgroundValid(value.DimColor) &&
            InRange(value.Dim, 1) && InRange(value.Blur, 30) && InRange(value.Brightness, 200) && InRange(value.Saturation, 200) && InRange(value.SurfaceOpacity, 1) && InRange(value.SurfaceBlur, 16) && OptionalOpacity(value.PanelOpacity) && OptionalOpacity(value.CardOpacity) && OptionalOpacity(value.TableOpacity) && OptionalOpacity(value.NavigationOpacity) && OptionalOpacity(value.DialogOpacity) && InRange(value.VideoVolume, 1) && double.IsFinite(value.VideoSpeed) && value.VideoSpeed >= .25 && value.VideoSpeed <= 2;
    }
    internal static Settings Read()
    {
        if (!File.Exists(PathName)) return new Settings();
        var result = JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathName)) ?? throw new InvalidDataException(NativeLocalization.Text("error.settingsEmpty"));
        if (result.SchemaVersion > 1 || result.SchemaVersion < 0) throw new InvalidDataException(NativeLocalization.Text("error.settingsVersion"));
        result.SchemaVersion = 1;
        if (!IsProfilePathValid(result.ProfilePath)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!CatalogUpdateSchedule.IsValid(result.AutoUpdateCatalog)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!IsProfilePathValid(result.AutoBackupDirectory) || result.AutoBackupCount is < 1 or > 50) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!double.IsFinite(result.ZoomFactor) || result.ZoomFactor < .25 || result.ZoomFactor > 5) result.ZoomFactor = 1;
        if (result.StartupTab is not ("catalog" or "garage" or "stats" or "last")) result.StartupTab = "catalog";
        if (result.CloseAction is not ("exit" or "tray")) result.CloseAction = "exit";
        if (result.LastTab is not ("catalog" or "garage" or "stats")) result.LastTab = "catalog";
        if (result.CatalogView is not ("table" or "cards")) result.CatalogView = "table";
        if (result.GarageView is not ("table" or "cards")) result.GarageView = "table";
        result.CatalogColumns?.MigrateLegacy();
        result.GarageColumns?.MigrateLegacy();
        if (result.CatalogColumns?.IsValid() != true) result.CatalogColumns = new();
        if (result.GarageColumns?.IsValid() != true) result.GarageColumns = new();
        if (result.LastCatalogView is not (null or "table" or "cards")) result.LastCatalogView = null;
        if (result.LastGarageView is not (null or "table" or "cards")) result.LastGarageView = null;
        if (!IsCardColumnsValid(result.CardColumns)) result.CardColumns = null;
        if (!IsDensityValid(result.Density)) result.Density = "standard";
        if (!IsTextSizeValid(result.TextSize)) result.TextSize = "standard";
        if (!IsCornerStyleValid(result.CornerStyle)) result.CornerStyle = "standard";
        if (!IsLengthUnitValid(result.LengthUnit)) result.LengthUnit = "original";
        if (!UnitPreferences.IsValid(result.Units, result.LengthUnit)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!ShortcutBindings.IsValid(result.Shortcuts)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!IsRadarStyleValid(result.RadarFill, result.RadarFillOpacity, result.RadarLineWidth)) { result.RadarFill = "auto"; result.RadarFillOpacity = .10; result.RadarLineWidth = 2; }
        if (!IsLanguageAvailable(result.Language)) result.Language = "ru";
        if (!IsThemeReference(result.Theme)) result.Theme = "horizon";
        if (result.ThemeBackgroundMode is not ("theme" or "shared" or "default")) result.ThemeBackgroundMode = "theme";
        if (result.BackgroundId is not null && (!Guid.TryParse(result.BackgroundId, out var backgroundId) || backgroundId == Guid.Empty)) result.BackgroundId = null;
        if (!IsSolidBackgroundValid(result.SolidBackgroundColor) || result.BackgroundId is not null) result.SolidBackgroundColor = null;
        if (!IsBackgroundValid(result.Background)) result.Background = new BackgroundOptions();
        if (result.SharedThemeBackground is not null && !ThemeBackgroundState.IsValid(result.SharedThemeBackground)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!IsPreviewBackgroundValid(result.CarPreview)) result.CarPreview = new PreviewBackground();
        if (!IsPreviewBackgroundValid(result.PartPreview)) result.PartPreview = new PreviewBackground();
        return result;
    }
    internal static Settings ReadOrDefault()
    {
        try { return Read(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return new Settings(); }
    }
    internal static (Settings Settings, string? Error) ReadWithStatus()
    {
        try { return (Read(), null); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        { return (new Settings(), ex.Message); }
    }
    // Called only after explicit user confirmation. The original remains in place if backup creation fails.
    internal static string? Recover()
    {
        string? backup = null;
        if (File.Exists(PathName))
        {
            backup = PathName + ".recovery-" + Guid.NewGuid().ToString("N") + ".bak";
            File.Copy(PathName, backup, overwrite: false);
        }
        Save(new Settings());
        return backup;
    }
    internal static string? GameDirectory() => ReadOrDefault().GameDirectory;
    internal static void Save(Settings settings)
    {
        Validate(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        string temporary = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Options));
            if (File.Exists(PathName)) File.Replace(temporary, PathName, null);
            else File.Move(temporary, PathName);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    internal static void Validate(Settings settings, Func<string?, bool>? languageAvailable = null)
    {
        if (!IsProfilePathValid(settings.ProfilePath)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!CatalogUpdateSchedule.IsValid(settings.AutoUpdateCatalog)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!IsProfilePathValid(settings.AutoBackupDirectory) || settings.AutoBackupCount is < 1 or > 50) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!UnitPreferences.IsValid(settings.Units, settings.LengthUnit)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!ShortcutBindings.IsValid(settings.Shortcuts)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (settings.CloseAction is not ("exit" or "tray")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (settings.CatalogColumns?.IsValid() != true || settings.GarageColumns?.IsValid() != true) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (settings.ThemeBackgroundMode is not ("theme" or "shared" or "default") || settings.SharedThemeBackground is not null && !ThemeBackgroundState.IsValid(settings.SharedThemeBackground)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!IsDensityValid(settings.Density) || !IsTextSizeValid(settings.TextSize) || !IsCornerStyleValid(settings.CornerStyle) || !IsLengthUnitValid(settings.LengthUnit) || !IsRadarStyleValid(settings.RadarFill, settings.RadarFillOpacity, settings.RadarLineWidth) || !IsSolidBackgroundValid(settings.SolidBackgroundColor) || settings.SolidBackgroundColor is not null && settings.BackgroundId is not null) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
        if (!double.IsFinite(settings.ZoomFactor) || settings.ZoomFactor < .25 || settings.ZoomFactor > 5 || (settings.StartupTab is not ("catalog" or "garage" or "stats" or "last")) || (settings.LastTab is not ("catalog" or "garage" or "stats")) || (settings.CatalogView is not ("table" or "cards")) || (settings.GarageView is not ("table" or "cards")) || (settings.LastCatalogView is not (null or "table" or "cards")) || (settings.LastGarageView is not (null or "table" or "cards")) || !IsCardColumnsValid(settings.CardColumns) || !(languageAvailable ?? IsLanguageAvailable)(settings.Language) || !IsThemeReference(settings.Theme) || !IsBackgroundValid(settings.Background) || !IsPreviewBackgroundValid(settings.CarPreview) || !IsPreviewBackgroundValid(settings.PartPreview) || (settings.BackgroundId is not null && (!Guid.TryParse(settings.BackgroundId, out var backgroundId) || backgroundId == Guid.Empty))) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
    }
    internal static string? BackupAndSave(Settings settings)
    {
        Validate(settings);
        string? backup = null;
        if (File.Exists(PathName)) { backup = PathName + ".before-import-" + Guid.NewGuid().ToString("N") + ".bak"; File.Copy(PathName, backup, overwrite: false); }
        Save(settings); return backup;
    }
    internal static string SetGameDirectory(string folder)
    {
        var root = GarageDiscovery.ValidGameRoot(folder) ?? throw new InvalidDataException(NativeLocalization.Text("error.gameFolder"));
        var settings = Read(); settings.GameDirectory = root; Save(settings); return root;
    }
}
