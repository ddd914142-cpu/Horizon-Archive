using System.IO;
using System.IO.Compression;

namespace HorizonArchive;

/// <summary>Transfers themes without extracting archive paths into the filesystem.</summary>
internal static class ThemePackageTransfer
{
    internal static UserThemeStore.Theme SelectExportContent(UserThemeStore.Theme source, bool includeMedia, bool includePreviews)
    {
        var appearance = source.Appearance;
        if (!includeMedia && appearance is not null) appearance = appearance with { SolidColor = null };
        if (!includePreviews && appearance is not null) appearance = appearance with { CarPreviewMode = null, CarPreviewColor = null, PartPreviewMode = null, PartPreviewColor = null };
        return new UserThemeStore.Theme { Id = source.Id, Name = source.Name, BasePreset = source.BasePreset, Overrides = new(source.Overrides, StringComparer.Ordinal), BackgroundId = includeMedia ? source.BackgroundId : null, Appearance = appearance, Extra = source.Extra };
    }
    internal static ThemePackage.Appearance FromBackgroundOptions(AppSettings.BackgroundOptions value, AppSettings.PreviewBackground? car = null, AppSettings.PreviewBackground? part = null, string? solidColor = null)
    {
        if (!AppSettings.IsBackgroundValid(value)) throw new InvalidDataException("Invalid background options.");
        if (car is not null && !AppSettings.IsPreviewBackgroundValid(car) || part is not null && !AppSettings.IsPreviewBackgroundValid(part)) throw new InvalidDataException("Invalid preview background.");
        if (!AppSettings.IsSolidBackgroundValid(solidColor)) throw new InvalidDataException("Invalid solid background color.");
        return new ThemePackage.Appearance(value.Fit, value.Opacity, value.SurfaceOpacity, value.VideoMuted, value.VideoLoop, value.VideoVolume, value.PositionX, value.PositionY, value.Dim, value.Blur, value.Brightness, value.Saturation, value.VideoSpeed, value.VideoPauseUnfocused, car?.Mode, car?.Color, part?.Mode, part?.Color, solidColor, value.PanelOpacity, value.CardOpacity, value.TableOpacity, value.NavigationOpacity, value.DialogOpacity, value.SurfaceBlur, value.Scale, value.DimColor);
    }
    internal static AppSettings.BackgroundOptions ToBackgroundOptions(ThemePackage.Appearance value, AppSettings.BackgroundOptions? previous = null)
    {
        ThemePackage.ValidateAppearance(value);
        return new AppSettings.BackgroundOptions { Fit = value.Fit, PositionX = value.PositionX, PositionY = value.PositionY, Scale = value.BackgroundScale, DimColor = value.DimColor, Opacity = value.BackgroundOpacity, SurfaceOpacity = value.SurfaceOpacity, SurfaceBlur = value.SurfaceBlur, PanelOpacity = value.PanelOpacity, CardOpacity = value.CardOpacity, TableOpacity = value.TableOpacity, NavigationOpacity = value.NavigationOpacity, DialogOpacity = value.DialogOpacity, Dim = value.Dim, Blur = value.Blur, Brightness = value.Brightness, Saturation = value.Saturation, VideoMuted = value.Muted, VideoLoop = value.Loop, VideoVolume = value.Volume, VideoSpeed = value.VideoSpeed, VideoPauseUnfocused = value.PauseUnfocused, Extra = previous?.Extra };
    }
    internal static ThemePackage.Package Export(UserThemeStore.Theme theme, byte[] preview)
    {
        string? name = null; byte[]? media = null;
        if (theme.BackgroundId is not null)
        {
            var item = BackgroundLibrary.Find(theme.BackgroundId) ?? throw new InvalidDataException("Theme background not found.");
            string path = BackgroundLibrary.AssetPath(item);
            if (!File.Exists(path) || new FileInfo(path).Length > 64 * 1024 * 1024) throw new InvalidDataException("Theme background unavailable or too large.");
            media = File.ReadAllBytes(path); name = "media/background" + item.Extension;
        }
        return new(new("HorizonArchiveTheme", 1, theme.Name, theme.BasePreset), new(theme.Overrides, StringComparer.Ordinal), theme.Appearance ?? new(), preview, name, media);
    }
    internal static void ExportStream(UserThemeStore.Theme theme, byte[] preview, Stream output)
    {
        var metadata = new ThemePackage.Package(new("HorizonArchiveTheme", 1, theme.Name, theme.BasePreset), new(theme.Overrides, StringComparer.Ordinal), theme.Appearance ?? new(), preview);
        if (theme.BackgroundId is null) { ThemePackageStreaming.Export(output, metadata, null, null); return; }
        var item = BackgroundLibrary.Find(theme.BackgroundId) ?? throw new InvalidDataException("Theme background not found.");
        using var media = File.OpenRead(BackgroundLibrary.AssetPath(item));
        ThemePackageStreaming.Export(output, metadata, "media/background" + item.Extension, media);
    }
    internal static UserThemeStore.Library InstallStream(ThemePackageStreaming.Contents contents, ZipArchive archive, Func<UserThemeStore.Theme, UserThemeStore.Library>? persist = null)
    {
        var package = contents.Package; BackgroundLibrary.Item? item = null;
        try
        {
            if (contents.MediaName is not null)
            {
                using var media = archive.GetEntry(contents.MediaName)!.Open();
                item = BackgroundLibrary.ImportStream("background" + Path.GetExtension(contents.MediaName), media);
            }
            var theme = new UserThemeStore.Theme { Id = Guid.NewGuid().ToString(), Name = package.Metadata.Name, BasePreset = package.Metadata.BasePreset, Overrides = new(package.Palette, StringComparer.Ordinal), BackgroundId = item?.Id, Appearance = package.Appearance == new ThemePackage.Appearance() && item is null ? null : package.Appearance };
            return (persist ?? UserThemeStore.Upsert)(theme);
        }
        catch (Exception failure)
        {
            if (item is not null) { try { BackgroundLibrary.Remove(item.Id, null); } catch (Exception rollback) { throw new AggregateException("Theme import failed and the media copy could not be removed.", failure, rollback); } }
            throw;
        }
    }
    internal static UserThemeStore.Theme Import(ThemePackage.Package package)
    {
        if (package.Background is not null || package.Appearance != new ThemePackage.Appearance())
            throw new InvalidDataException(NativeLocalization.Text("themePackage.unsupportedMedia"));
        return new UserThemeStore.Theme { Id = Guid.NewGuid().ToString(), Name = package.Metadata.Name, BasePreset = package.Metadata.BasePreset, Overrides = new(package.Palette, StringComparer.Ordinal) };
    }
    internal static UserThemeStore.Library Install(ThemePackage.Package package, Func<UserThemeStore.Theme, UserThemeStore.Library>? persist = null)
    {
        ThemePackage.Validate(package);
        BackgroundLibrary.Item? item = null;
        try
        {
            if (package.Background is not null)
                item = BackgroundLibrary.ImportBytes("background" + Path.GetExtension(package.BackgroundName!), package.Background);
            var theme = new UserThemeStore.Theme
            {
                Id = Guid.NewGuid().ToString(), Name = package.Metadata.Name, BasePreset = package.Metadata.BasePreset,
                Overrides = new(package.Palette, StringComparer.Ordinal), BackgroundId = item?.Id,
                Appearance = package.Appearance == new ThemePackage.Appearance() && item is null ? null : package.Appearance
            };
            return (persist ?? UserThemeStore.Upsert)(theme);
        }
        catch (Exception failure)
        {
            if (item is not null)
            {
                try { BackgroundLibrary.Remove(item.Id, null); }
                catch (Exception rollback) { throw new AggregateException("Theme import failed and the media copy could not be removed.", failure, rollback); }
            }
            throw;
        }
    }
}
