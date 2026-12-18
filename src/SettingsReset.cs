using System.IO;
using System.Text.Json;

namespace HorizonArchive;

/// <summary>Builds reset settings without modifying the live settings or user data.</summary>
internal static class SettingsReset
{
    internal static AppSettings.Settings CreateAppearance(AppSettings.Settings current)
    {
        var result = JsonSerializer.Deserialize<AppSettings.Settings>(JsonSerializer.Serialize(current)) ?? throw new InvalidDataException("Invalid settings snapshot.");
        result.Theme = "horizon"; result.ThemeBackgroundMode = "theme"; result.BackgroundId = null; result.SolidBackgroundColor = null;
        result.Background = new(); result.SharedThemeBackground = null; result.CarPreview = new(); result.PartPreview = new();
        result.ResourceSaving = false; result.ZoomFactor = 1; result.Density = "standard"; result.TextSize = "standard";
        result.CornerStyle = "standard"; result.InterfaceAnimations = true;
        return result;
    }
    internal static AppSettings.Settings CreateRadar(AppSettings.Settings current)
    {
        var result = JsonSerializer.Deserialize<AppSettings.Settings>(JsonSerializer.Serialize(current)) ?? throw new InvalidDataException("Invalid settings snapshot.");
        result.RadarShowScale = result.RadarHighlightBest = result.RadarShowStock = true;
        result.RadarRememberReference = false; result.RadarFill = "auto"; result.RadarFillOpacity = .1; result.RadarLineWidth = 2;
        return result;
    }
    internal static AppSettings.Settings CreateGeneral(AppSettings.Settings current)
    {
        var result = JsonSerializer.Deserialize<AppSettings.Settings>(JsonSerializer.Serialize(current)) ?? throw new InvalidDataException("Invalid settings snapshot.");
        result.StartupTab = "catalog"; result.RememberWindow = true; result.ShowZoomNotice = true;
        result.Language = "ru"; result.MinimizeToTray = false; result.CloseAction = "exit";
        return result;
    }
    internal static AppSettings.Settings CreateCatalog(AppSettings.Settings current)
    {
        var result = JsonSerializer.Deserialize<AppSettings.Settings>(JsonSerializer.Serialize(current)) ?? throw new InvalidDataException("Invalid settings snapshot.");
        result.CatalogView = result.GarageView = "table";
        result.RememberViews = result.RememberFilters = result.RememberSorting = result.RememberScroll = false;
        result.GroupGarageModels = false;
        result.CatalogColumns = new(); result.GarageColumns = new();
        result.CardColumns = "4";
        result.ShowLiveries = result.ShowUpgradeImages = true;
        return result;
    }
    internal static AppSettings.Settings CreateAll(AppSettings.Settings current) => new()
    {
        // These values were not reset by the existing UI and are not user content.
        GameDirectory = current.GameDirectory,
        WindowPlacement = current.WindowPlacement,
        LastTab = current.LastTab,
        LastCatalogView = current.LastCatalogView,
        LastGarageView = current.LastGarageView,
        Extra = current.Extra is null ? null : new(current.Extra),
        // Explicit default prevents an old WebView column choice overriding the reset.
        CardColumns = "4"
    };

    // The configuration file is committed once. Reversible native side effects are
    // restored if a preceding action or the commit fails.
    internal static AppSettings.Settings Commit(AppSettings.Settings current, IStartupStore startup, string executable,
        Action<bool, string> configureTray, Action<AppSettings.Settings> save, bool generalOnly = false)
    {
        var reset = generalOnly ? CreateGeneral(current) : CreateAll(current);
        AppSettings.Validate(reset);
        var status = StartupRegistration.Inspect(startup, executable);
        string? previousCommand = status.Registered ? startup.Read() as string : null;
        if (status.Registered && previousCommand is null) throw new InvalidDataException("Startup registration changed during reset.");
        bool removed = false, trayAttempted = false;
        try
        {
            if (previousCommand is not null) { startup.Remove(); removed = true; }
            trayAttempted = true; configureTray(false, "exit");
            save(reset);
            return reset;
        }
        catch (Exception original)
        {
            var failures = new List<Exception>();
            if (trayAttempted) try { configureTray(current.MinimizeToTray, current.CloseAction); } catch (Exception error) { failures.Add(error); }
            if (removed) try { startup.Write(previousCommand!); } catch (Exception error) { failures.Add(error); }
            if (failures.Count > 0) throw new AggregateException("Settings reset failed and some changes could not be restored.", new[] { original }.Concat(failures));
            throw;
        }
    }
}
