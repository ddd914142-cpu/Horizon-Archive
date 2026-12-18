namespace HorizonArchive;

// The active theme can temporarily replace the shared background without losing it.
internal static class ThemeBackgroundState
{
    internal sealed class Snapshot
    {
        public string? BackgroundId { get; set; }
        public string? SolidBackgroundColor { get; set; }
        public AppSettings.BackgroundOptions Background { get; set; } = new();
        public AppSettings.PreviewBackground CarPreview { get; set; } = new();
        public AppSettings.PreviewBackground PartPreview { get; set; } = new();
    }

    internal static bool IsValid(Snapshot value) =>
        (value.BackgroundId is null || Guid.TryParse(value.BackgroundId, out var id) && id != Guid.Empty) &&
        AppSettings.IsSolidBackgroundValid(value.SolidBackgroundColor) &&
        !(value.BackgroundId is not null && value.SolidBackgroundColor is not null) &&
        AppSettings.IsBackgroundValid(value.Background) && AppSettings.IsPreviewBackgroundValid(value.CarPreview) && AppSettings.IsPreviewBackgroundValid(value.PartPreview);

    internal static void CaptureSharedBeforeThemeEdit(AppSettings.Settings settings)
    {
        if (settings.ThemeBackgroundMode != "theme" || !settings.Theme.StartsWith("custom:", StringComparison.Ordinal)) return;
        settings.SharedThemeBackground ??= new Snapshot { BackgroundId = settings.BackgroundId, SolidBackgroundColor = settings.SolidBackgroundColor,
            Background = settings.Background, CarPreview = settings.CarPreview, PartPreview = settings.PartPreview };
    }

    internal static void Apply(AppSettings.Settings settings, UserThemeStore.Theme? theme)
    {
        if (settings.ThemeBackgroundMode == "shared" || settings.ThemeBackgroundMode == "theme" && theme?.BackgroundId is null && theme?.Appearance is null)
        {
            if (settings.SharedThemeBackground is not { } shared) return;
            settings.BackgroundId = shared.BackgroundId; settings.SolidBackgroundColor = shared.SolidBackgroundColor;
            settings.Background = shared.Background; settings.CarPreview = shared.CarPreview; settings.PartPreview = shared.PartPreview;
            settings.SharedThemeBackground = null;
            return;
        }
        settings.SharedThemeBackground ??= new Snapshot { BackgroundId = settings.BackgroundId, SolidBackgroundColor = settings.SolidBackgroundColor,
            Background = settings.Background, CarPreview = settings.CarPreview, PartPreview = settings.PartPreview };
        if (settings.ThemeBackgroundMode == "default")
        {
            settings.BackgroundId = null; settings.SolidBackgroundColor = null;
            settings.Background = new(); settings.CarPreview = new(); settings.PartPreview = new();
            return;
        }
        var a = theme!.Appearance ?? new ThemePackage.Appearance();
        settings.BackgroundId = theme.BackgroundId; settings.SolidBackgroundColor = a.SolidColor;
        settings.Background = ThemePackageTransfer.ToBackgroundOptions(a, settings.Background);
        var sharedPreview = settings.SharedThemeBackground;
        settings.CarPreview = a.CarPreviewMode is null ? sharedPreview.CarPreview : new AppSettings.PreviewBackground { Mode = a.CarPreviewMode, Color = a.CarPreviewColor!, Extra = sharedPreview.CarPreview.Extra };
        settings.PartPreview = a.PartPreviewMode is null ? sharedPreview.PartPreview : new AppSettings.PreviewBackground { Mode = a.PartPreviewMode, Color = a.PartPreviewColor!, Extra = sharedPreview.PartPreview.Extra };
    }
}
