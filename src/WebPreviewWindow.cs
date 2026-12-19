using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Automation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace HorizonArchive;

internal sealed class WebPreviewWindow : Window
{
    private readonly WebView2 web = new();
    private readonly Grid loadingScreen = new() { Background = new SolidColorBrush(Color.FromRgb(15, 20, 17)) };
    private readonly JsonSerializerOptions json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly List<Car> cars;
    private Dictionary<string, long> catalogPrices = new(StringComparer.Ordinal);
    private List<GarageReader.GarageEntry> garage = new();
    private Dictionary<string, bool> overrides = new(StringComparer.Ordinal);
    private Button? minimizeButton, maximizeButton, closeButton;
    private bool busy;
    private bool backupOperation;
    private bool autoBackupAttempted;
    private bool autoCatalogAttempted;
    private bool closing;
    private bool closeConfirmationOpen;
    private bool closeWhenIdle;
    private bool closeAfterRestore;
    private bool requestExit;
    private bool minimizeToTray;
    private string closeAction = "exit";
    private TrayController? tray;
    private BitmapSource? themeIconSource;
    private string? themeIconColor;
    private bool trayStartupFailed;
    private WindowState lastNonMinimizedState = WindowState.Normal;
    private long watchGeneration;
    private SaveChangeMonitor? saveMonitor;
    private string? bootstrapId;
    private Task<Dictionary<string, long>>? catalogCarIds;
    private IReadOnlyList<GarageDiscovery.SaveCandidate> saveCandidates = Array.Empty<GarageDiscovery.SaveCandidate>();
    internal WebPreviewWindow()
    {
        // WPF's working area is in device-independent units and excludes the taskbar.
        // A saved placement, when enabled, is restored later in SourceInitialized.
        var workArea = SystemParameters.WorkArea;
        Title = "Horizon Archive";
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/HorizonArchive.ico", UriKind.Absolute));
        MinWidth = Math.Min(800, workArea.Width); MinHeight = Math.Min(500, workArea.Height);
        Width = Math.Min(1400, workArea.Width); Height = Math.Min(900, workArea.Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResize; Background = Brushes.Transparent;
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 38, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 38, 0, 0), CornerRadius = new CornerRadius(8), UseAeroCaptionButtons = false });
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (HwndSource.FromHwnd(handle)?.CompositionTarget is { } target) target.BackgroundColor = Colors.Transparent;
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            {
                int preference = 2; // DWMWCP_ROUND
                _ = DwmSetWindowAttribute(handle, 33, ref preference, sizeof(int));
            }
            var settings = AppSettings.ReadOrDefault();
            if (settings.RememberWindow) if (settings.WindowPlacement is { } placement) WindowPlacementNative.Restore(this, placement);
        };
        web.DefaultBackgroundColor = System.Drawing.Color.FromArgb(15, 20, 17);
        web.Visibility = Visibility.Hidden;
        var initialSettings = AppSettings.ReadOrDefault();
        NativeLocalization.Language = initialSettings.Language;
        try { ConfigureTray(initialSettings.MinimizeToTray, initialSettings.CloseAction); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        { trayStartupFailed = true; DiagnosticLog.Write(AppSettings.DataDirectory, "other", ex); }
        Content = CreateChrome();
        cars = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        Loaded += async (_, _) => { if (trayStartupFailed) ArchiveDialog.Show(this, NativeLocalization.Text("tray.unavailable"), error: true); await LoadPage(); };
        StateChanged += async (_, _) => await SendVideoWindowState();
        StateChanged += (_, _) =>
        {
            if (WindowState != WindowState.Minimized) lastNonMinimizedState = WindowState;
            else if (minimizeToTray && tray is not null) Dispatcher.BeginInvoke(() => { if (!closing && WindowState == WindowState.Minimized) HideToTray(); });
        };
        IsVisibleChanged += async (_, _) => await SendVideoWindowState();
        Activated += async (_, _) => await SendVideoWindowState();
        Deactivated += async (_, _) => await SendVideoWindowState();
        Closing += (_, e) =>
        {
            if (!requestExit && !closeAfterRestore && closeAction == "tray" && tray is not null)
            {
                e.Cancel = true; Dispatcher.BeginInvoke(new Action(HideToTray)); return;
            }
            if (busy && !closeAfterRestore)
            {
                e.Cancel = true;
                if (closeConfirmationOpen || closeWhenIdle) return;
                closeConfirmationOpen = true;
                bool confirmed;
                try { confirmed = ArchiveDialog.Show(this, NativeLocalization.Text("native.closeAfterOperation"), confirm: true); }
                finally { closeConfirmationOpen = false; }
                if (confirmed) { closeWhenIdle = true; requestExit = true; _ = CloseAfterOperationAsync(); }
                else requestExit = false;
                return;
            }
            if (backupOperation) return;
            try
            {
                var settings = AppSettings.Read();
                if (!settings.RememberWindow) return;
                var placement = WindowPlacementNative.Capture(this);
                if (placement is not null) { settings.WindowPlacement = placement; AppSettings.Save(settings); }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            { DiagnosticLog.Write(AppSettings.DataDirectory, "window-placement", ex); }
        };
        Closed += async (_, _) => { closing = true; tray?.Dispose(); tray = null; await StopSaveMonitorAsync(); };
    }

    private void ConfigureTray(bool minimize, string action)
    {
        if (minimize || action == "tray")
        {
            if (tray is null)
            {
                tray = new TrayController(RestoreFromTray, () => { requestExit = true; Close(); });
                if (themeIconSource is not null) tray.SetThemeIcon(themeIconSource);
            }
        }
        else { tray?.Dispose(); tray = null; }
        minimizeToTray = minimize; closeAction = action;
    }

    private void HideToTray()
    {
        if (closing || tray is null) return;
        ShowInTaskbar = false; Hide();
    }

    internal void RestoreFromTray()
    {
        ShowInTaskbar = true;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = lastNonMinimizedState;
        Activate();
    }

    private async Task CloseAfterOperationAsync()
    {
        // Let the active import or write complete instead of abandoning it mid-operation.
        await Task.Yield();
        while (busy && !closing) await Task.Delay(150);
        if (!closing) Close();
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private UIElement CreateChrome()
    {
        var root = new DockPanel { Background = Brushes.Transparent };
        var title = new DockPanel { Height = 38, Background = new SolidColorBrush(Color.FromArgb(218, 27, 35, 31)), LastChildFill = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var minimize = minimizeButton = CaptionButton("─", NativeLocalization.Text("native.minimize")); minimize.Click += (_, _) => SystemCommands.MinimizeWindow(this);
        var maximize = maximizeButton = CaptionButton("□", NativeLocalization.Text("native.maximize")); maximize.Click += (_, _) => { if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this); else SystemCommands.MaximizeWindow(this); };
        StateChanged += (_, _) => { bool expanded = WindowState == WindowState.Maximized; maximize.Content = expanded ? "❐" : "□"; maximize.ToolTip = expanded ? NativeLocalization.Text("native.restore") : NativeLocalization.Text("native.maximize"); AutomationProperties.SetName(maximize, expanded ? NativeLocalization.Text("native.restore") : NativeLocalization.Text("native.maximize")); };
        var close = closeButton = CaptionButton("×", NativeLocalization.Text("native.close")); close.Click += (_, _) => Close();
        buttons.Children.Add(minimize); buttons.Children.Add(maximize); buttons.Children.Add(close);
        DockPanel.SetDock(buttons, Dock.Right); title.Children.Add(buttons);
        title.Children.Add(new TextBlock { Text = "HORIZON ARCHIVE", Foreground = new SolidColorBrush(Color.FromRgb(210, 255, 67)), FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold, FontSize = 12, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        DockPanel.SetDock(title, Dock.Top); root.Children.Add(title);
        loadingScreen.Children.Add(new TextBlock { Text = NativeLocalization.Text("native.loading"), Foreground = new SolidColorBrush(Color.FromRgb(177, 187, 179)), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        var content = new Grid { Background = loadingScreen.Background };
        content.Children.Add(loadingScreen); content.Children.Add(web); root.Children.Add(content); return root;
    }

    private void RefreshCaptionLocalization()
    {
        void Update(Button? button, string key)
        {
            if (button is null) return;
            string label = NativeLocalization.Text(key); button.ToolTip = label; AutomationProperties.SetName(button, label);
        }
        Update(minimizeButton, "native.minimize");
        Update(maximizeButton, WindowState == WindowState.Maximized ? "native.restore" : "native.maximize");
        Update(closeButton, "native.close");
        tray?.RefreshText();
    }

    private static Button CaptionButton(string glyph, string name)
    {
        var button = new Button { Content = glyph, ToolTip = name, Width = 48, Height = 32, FontSize = 16, FontWeight = FontWeights.Normal, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = Brushes.White, Padding = new Thickness(0), Focusable = true };
        AutomationProperties.SetName(button, name); WindowChrome.SetIsHitTestVisibleInChrome(button, true); return button;
    }

    private async Task SendVideoWindowState()
    {
        if (web.CoreWebView2 is null) return;
        try { await web.CoreWebView2.ExecuteScriptAsync("window.horizonVideoWindowState?.(" + (WindowState == WindowState.Minimized || !IsVisible ? "true" : "false") + "," + (IsActive ? "true" : "false") + ")"); }
        catch (InvalidOperationException) { }
        catch (COMException) { }
    }

    private async Task LoadPage()
    {
        string stage = "load-data";
        try
        {
            var catalog = CatalogStore.Load();
            if (catalog is not null) { cars.Clear(); cars.AddRange(catalog.Cars); }
            var state = StateStore.Load();
            if (state is not null)
            {
                garage = state.Garage;
                if (state.Version == 2) overrides = new(state.Overrides!, StringComparer.Ordinal);
                else
                {
                    var existing = state.Owned.ToHashSet(StringComparer.Ordinal); var imported = GarageNames();
                    foreach (var name in existing.Except(imported)) overrides[name] = true;
                    foreach (var name in imported.Except(existing)) overrides[name] = false;
                }
            }
            var folder = AppSettings.WebProfileDirectory;
            stage = "create-webview-environment";
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: folder);
            stage = "initialize-webview";
            await web.EnsureCoreWebView2Async(env);
            stage = "configure-webview";
            var initialSettings = AppSettings.ReadOrDefault();
            web.ZoomFactor = initialSettings.ZoomFactor;
            web.ZoomFactorChanged += async (_, _) =>
            {
                try
                {
                    var saved = AppSettings.Read(); saved.ZoomFactor = web.ZoomFactor; AppSettings.Save(saved);
                    await web.CoreWebView2.ExecuteScriptAsync("window.horizonZoomChanged?.(" + JsonSerializer.Serialize(web.ZoomFactor) + ")");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
                {
                    await web.CoreWebView2.ExecuteScriptAsync("window.horizonSettingsError?.(" + JsonSerializer.Serialize(NativeLocalization.Text("native.zoomSaveFailed", ("error", ex.Message))) + ")");
                }
            };
            web.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
            web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            web.CoreWebView2.ScriptDialogOpening += (_, args) =>
            {
                if (args.Kind == CoreWebView2ScriptDialogKind.Alert) { ArchiveDialog.Show(this, args.Message); args.Accept(); }
                else if (args.Kind == CoreWebView2ScriptDialogKind.Confirm && ArchiveDialog.Show(this, args.Message, confirm: true)) args.Accept();
            };
            web.CoreWebView2.SetVirtualHostNameToFolderMapping("horizon-archive.localhost", Path.Combine(AppContext.BaseDirectory, "WebUI"), CoreWebView2HostResourceAccessKind.DenyCors);
            web.CoreWebView2.NavigationStarting += (_, args) =>
            {
                if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.Equals(uri.Host, "horizon-archive.localhost", StringComparison.OrdinalIgnoreCase)) args.Cancel = true;
            };
            web.CoreWebView2.NavigationCompleted += async (_, args) =>
            {
                if (!args.IsSuccess)
                {
                    DiagnosticLog.Write(AppSettings.DataDirectory, "startup", new InvalidOperationException(), "navigation", (int)args.WebErrorStatus);
                    ArchiveDialog.Show(this, NativeLocalization.Text("native.uiLoadFailed", ("error", args.WebErrorStatus)), error: true);
                    requestExit = true;
                    Close();
                    return;
                }
                await SendVideoWindowState();
                web.Visibility = Visibility.Visible;
                loadingScreen.Visibility = Visibility.Collapsed;
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonZoomChanged?.(" + JsonSerializer.Serialize(web.ZoomFactor) + ")");
                if (!autoBackupAttempted) { autoBackupAttempted = true; _ = CreateStartupBackupAsync(); }
                if (!autoCatalogAttempted) { autoCatalogAttempted = true; _ = UpdateCatalogOnStartupAsync(); }
                _ = RefreshCatalogPricesAsync();
            };
            web.CoreWebView2.NewWindowRequested += (_, args) => { args.Handled = true; };
            web.CoreWebView2.AddWebResourceRequestedFilter("https://images.horizon-archive.localhost/*", CoreWebView2WebResourceContext.Image);
            web.CoreWebView2.AddWebResourceRequestedFilter("https://backgrounds.horizon-archive.localhost/*", CoreWebView2WebResourceContext.Image);
            web.CoreWebView2.AddWebResourceRequestedFilter("https://backgrounds.horizon-archive.localhost/*", CoreWebView2WebResourceContext.Media);
            web.CoreWebView2.WebResourceRequested += (sender, args) =>
            {
                if (Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var uri) && string.Equals(uri.Host, "backgrounds.horizon-archive.localhost", StringComparison.OrdinalIgnoreCase)) BackgroundRequested(sender, args);
                else ImageRequested(sender, args);
            };
            web.CoreWebView2.WebMessageReceived += MessageReceived;
            stage = "bootstrap";
            await UpdateBootstrap();
            stage = "navigation";
            web.CoreWebView2.Navigate("https://horizon-archive.localhost/index.html");
        }
        catch (WebView2RuntimeNotFoundException ex)
        {
            DiagnosticLog.Write(AppSettings.DataDirectory, "startup", ex, stage);
            ArchiveDialog.Show(this, NativeLocalization.Text("native.webViewMissing"), error: true);
            requestExit = true;
            Close();
        }
        catch (Exception ex) { DiagnosticLog.Write(AppSettings.DataDirectory, "startup", ex, stage); ArchiveDialog.Show(this, NativeLocalization.Text("native.appLoadFailed", ("error", ex.Message)), error: true); requestExit = true; Close(); }
    }

    private HashSet<string> GarageNames() => garage.Where(x => x.CatalogName is not null).Select(x => x.CatalogName!).ToHashSet(StringComparer.Ordinal);
    private async Task RefreshCatalogPricesAsync()
    {
        try
        {
            var snapshot = cars.ToArray();
            var prices = await Task.Run(() => GarageReader.CatalogPricesByName(GarageDiscovery.FindGameRoot(), snapshot));
            if (closing) return;
            catalogPrices = prices;
            foreach (var car in cars) car.BaseCost = prices.TryGetValue(car.Name, out long cost) ? cost : null;
            await web.CoreWebView2.ExecuteScriptAsync("window.horizonCatalogPrices?.(" + JsonSerializer.Serialize(prices, json) + ")");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Microsoft.Data.Sqlite.SqliteException or InvalidOperationException or System.Security.Cryptography.CryptographicException)
        {
            DiagnosticLog.Write(AppSettings.DataDirectory, "other", ex, "catalog-prices");
        }
    }
    private List<string> EffectiveOwned()
    {
        var result = GarageNames();
        foreach (var pair in overrides) { if (pair.Value) result.Add(pair.Key); else result.Remove(pair.Key); }
        return result.ToList();
    }
    private object Snapshot()
    {
        var settingsStatus = AppSettings.ReadWithStatus();
        var pendingUi = PendingUiRestore.Read(AppSettings.DataDirectory);
        UserThemeStore.Library? customThemes = null; string? customThemesError = null;
        try { customThemes = UserThemeStore.Read(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { customThemesError = ex.Message; }
        BackgroundLibrary.Library? backgrounds = null; string? backgroundsError = null;
        try { backgrounds = BackgroundLibrary.Read(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { backgroundsError = ex.Message; }
        var instances = garage.Select(x => new { x.InstanceId, x.CarId, x.Name, x.CatalogName, x.Make, x.Year, @class = x.Class, performanceIndex = x.Pi, x.RawPi, x.Thumbnail, x.IsFavorite, x.Upgrades, x.PurchasedParts, x.TuneFileName, x.LiveryFileName, x.UnresolvedUpgrades, x.Ratings, x.StockRatings }).ToList();
        return new { cars, owned = EffectiveOwned(), settings = settingsStatus.Settings, settingsWarning = settingsStatus.Error, pendingUi = pendingUi is null ? null : new { digest = pendingUi.Digest, preferences = JsonSerializer.Deserialize<JsonElement>(pendingUi.Json) }, customThemes = customThemes?.Themes ?? new(), customThemesError, backgrounds = BackgroundLibrary.Describe(backgrounds ?? new()), backgroundsError, locales = LocalizationCatalog.Instance.Catalogs, appInfo = new { version = typeof(WebPreviewWindow).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "unknown", runtime = Environment.Version.ToString(), webView = web.CoreWebView2.Environment.BrowserVersionString, os = RuntimeInformation.OSDescription, architecture = RuntimeInformation.ProcessArchitecture.ToString(), dataDirectory = AppSettings.DataDirectory, startup = StartupRegistration.Current() }, profile = new { version = 1, instances, instanceCount = garage.Count, catalogMatches = garage.Count(x => x.CatalogName is not null), unmatchedInstances = garage.Count(x => x.CatalogName is null) } };
    }
    private async void BackgroundRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var deferral = e.GetDeferral(); Stream? pendingStream = null;
        try
        {
            var uri = new Uri(e.Request.Uri); string reference = uri.AbsolutePath.Trim('/');
            var item = BackgroundLibrary.Find(reference); string? path = item is null ? null : BackgroundLibrary.AssetPath(item);
            if (uri.Query == "?still=1" && item is not null && path is not null && (item.Extension is ".gif" or ".webp"))
            {
                byte[] still = await Task.Run(() => BackgroundStillFrame.Decode(path));
                e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(still, writable: false), 200, "OK", "Content-Type: image/png\r\nCache-Control: no-store");
                return;
            }
            pendingStream = await Task.Run<Stream?>(() =>
            {
                if (path is null || item is null || !File.Exists(path)) return null;
                var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                try
                {
                    byte[] header = new byte[64]; int used = 0, count;
                    while (used < header.Length && (count = stream.Read(header, used, header.Length - used)) > 0) used += count;
                    if (!ThemePackage.MediaHeaderMatches("background" + item.Extension, header.AsSpan(0, used))) { stream.Dispose(); return null; }
                    stream.Position = 0; return stream;
                }
                catch { stream.Dispose(); throw; }
            });
            string mime = item?.Extension switch { ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp", ".bmp" => "image/bmp", ".gif" => "image/gif", ".mp4" => "video/mp4", ".webm" => "video/webm", _ => "application/octet-stream" };
            if (pendingStream is null) e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(), 404, "Not Found", "Cache-Control: no-store");
            else
            {
                long length = pendingStream.Length;
                string? rangeHeader = e.Request.Headers.Contains("Range") ? e.Request.Headers.GetHeader("Range") : null;
                var range = MediaByteRange.Parse(rangeHeader, length);
                string headers = "Content-Type: " + mime + "\r\nCache-Control: no-store\r\nAccept-Ranges: bytes\r\nAccess-Control-Allow-Origin: https://horizon-archive.localhost";
                if (range.Status == MediaByteRange.Kind.Unsatisfiable)
                {
                    pendingStream.Dispose(); pendingStream = null;
                    e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(), 416, "Range Not Satisfiable", headers + "\r\nContent-Range: bytes */" + length);
                }
                else
                {
                    if (range.Status == MediaByteRange.Kind.Partial)
                    {
                        pendingStream = new MediaSegmentStream(pendingStream, range.Start, range.Length);
                        headers += "\r\nContent-Range: bytes " + range.Start + "-" + (range.Start + range.Length - 1) + "/" + length;
                    }
                    headers += "\r\nContent-Length: " + range.Length;
                    e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(pendingStream, range.Status == MediaByteRange.Kind.Partial ? 206 : 200, range.Status == MediaByteRange.Kind.Partial ? "Partial Content" : "OK", headers);
                    pendingStream = null; // WebView owns the response stream.
                }
            }
        }
        catch (Exception) { pendingStream?.Dispose(); e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(), 404, "Not Found", "Cache-Control: no-store"); }
        finally { deferral.Complete(); }
    }
    private async void ImageRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        try
        {
            var uri = new Uri(e.Request.Uri); var parts = uri.AbsolutePath.Trim('/').Split('/');
            GarageReader.GarageEntry? entry = parts.Length >= 2 && long.TryParse(parts[1], out var id) ? garage.FirstOrDefault(x => x.InstanceId == id) : null;
            string? icon = parts.Length == 3 && int.TryParse(parts[2], out var index) && entry is not null && index >= 0 && index < entry.Upgrades.Count ? entry.Upgrades[index].IconPath : null;
            long? stockId = null;
            if (parts.Length == 2 && parts[0] == "stock")
            {
                var catalogSnapshot = cars.ToArray();
                catalogCarIds ??= Task.Run(() => GarageReader.CatalogCarIds(GarageDiscovery.FindGameRoot(), catalogSnapshot));
                var ids = await catalogCarIds;
                if (ids.TryGetValue(Uri.UnescapeDataString(parts[1]), out var found)) stockId = found;
            }
            byte[]? bytes = await Task.Run(() =>
            {
                var image = stockId.HasValue ? GameImages.StockCar(stockId.Value) : entry is null ? null : parts[0] == "car" && parts.Length == 2 ? GameImages.Car(entry) : parts[0] == "stock-instance" && parts.Length == 2 ? GameImages.StockCar(entry.CarId) : parts[0] == "part" && icon is not null ? GameImages.Upgrade(icon) : null;
                if (image is not BitmapSource bitmap) return null;
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var buffer = new MemoryStream(); encoder.Save(buffer); return buffer.ToArray();
            });
            e.Response = bytes is null
                ? web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(), 404, "Not Found", "Cache-Control: no-store")
                : web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(bytes), 200, "OK", "Content-Type: image/png\r\nCache-Control: no-store");
        }
        catch (Exception)
        {
            e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(), 404, "Not Found", "Cache-Control: no-store");
        }
        finally { deferral.Complete(); }
    }

    private async Task WatchStatusAsync(string message)
    {
        if (closing || web.CoreWebView2 is null) return;
        try { await web.CoreWebView2.ExecuteScriptAsync("window.horizonWatchStatus?.(" + JsonSerializer.Serialize(message) + ")"); }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ObjectDisposedException) { }
    }

    private async Task CreateStartupBackupAsync()
    {
        try
        {
            if (!AppSettings.Read().AutoBackupEnabled) return;
            while (busy && !closing) await Task.Delay(200);
            if (closing) return;
            busy = true; backupOperation = true;
            try
            {
                await SetBackupUiBusyAsync(true);
                var settings = AppSettings.Read(); if (!settings.AutoBackupEnabled) return;
                string ui = await CaptureUiPreferencesAsync();
                var state = new StateStore.State(2, DateTimeOffset.Now, EffectiveOwned(), garage.ToList(), new(overrides, StringComparer.Ordinal));
                string directory = settings.AutoBackupDirectory ?? AppSettings.DataDirectory;
                var saved = await Task.Run(() => AutomaticBackupStore.Create(directory, settings.AutoBackupCount, state, settings, ui, () => UiPreferencesUnchanged(ui)));
                string message = NativeLocalization.Text(saved.PreservedModified > 0 ? "autoBackup.savedPreserved" : "autoBackup.saved", ("path", saved.Path), ("count", saved.PreservedModified));
                if (!closing) await web.CoreWebView2.ExecuteScriptAsync("window.horizonAutoBackupStatus?.(" + JsonSerializer.Serialize(message) + ")");
            }
            finally { await HideBackupUiBusyAsync(); backupOperation = false; busy = false; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or COMException or InvalidOperationException)
        {
            DiagnosticLog.Write(AppSettings.DataDirectory, "automatic-backup", ex);
            if (!closing && web.CoreWebView2 is not null)
            {
                string message = NativeLocalization.Text("autoBackup.failed", ("error", ex.Message));
                try { await web.CoreWebView2.ExecuteScriptAsync("window.horizonAutoBackupStatus?.(" + JsonSerializer.Serialize(message) + ")"); } catch (Exception error) when (error is COMException or InvalidOperationException) { }
            }
        }
    }

    private async Task UpdateCatalogOnStartupAsync()
    {
        try
        {
            if (AppSettings.Read().AutoUpdateCatalog == "off") return;
            while (busy && !closing) await Task.Delay(200);
            if (closing) return;
            var mode = AppSettings.Read().AutoUpdateCatalog;
            var last = CatalogStore.Load()?.UpdatedAt;
            if (!CatalogUpdateSchedule.IsDue(mode, last, DateTimeOffset.UtcNow)) return;
            busy = true;
            try
            {
                await web.CoreWebView2.ExecuteScriptAsync("document.querySelector('#update-catalog').disabled=true;document.querySelector('#update-status').textContent=HorizonI18n.text('bridge.readingCatalog')");
                await UpdateCatalogAsync();
            }
            finally { busy = false; }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Write(AppSettings.DataDirectory, "catalog-update", ex);
            if (!closing && web.CoreWebView2 is not null)
                try { await web.CoreWebView2.ExecuteScriptAsync("window.catalogFailed(" + JsonSerializer.Serialize(ex.Message) + ")"); } catch (Exception error) when (error is COMException or InvalidOperationException) { }
        }
    }

    private async Task UpdateCatalogAsync()
    {
        var downloaded = await CatalogStore.Download();
        if (closing) return;
        var before = cars.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        var after = downloaded.Cars.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        string? matchWarning = null; Dictionary<long, string>? namesById = null, previousNamesById = null;
        if (garage.Count > 0 || overrides.Count > 0)
        {
            try
            {
                string gameRoot = GarageDiscovery.FindGameRoot(); var previousCatalog = cars.ToArray(); bool hasManualOverrides = overrides.Count > 0;
                (namesById, previousNamesById) = await Task.Run(() => (GarageReader.CatalogNamesById(gameRoot, downloaded.Cars), hasManualOverrides ? GarageReader.CatalogNamesById(gameRoot, previousCatalog) : null));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Microsoft.Data.Sqlite.SqliteException or System.Security.Cryptography.CryptographicException)
            { matchWarning = NativeLocalization.Text("native.reconcileFailed", ("error", ex.Message)); }
        }
        if (closing) return;
        CatalogStore.Save(downloaded); cars.Clear(); cars.AddRange(downloaded.Cars); catalogCarIds = null;
        foreach (var car in cars) car.BaseCost = catalogPrices.TryGetValue(car.Name, out long cost) ? cost : null;
        if (namesById is not null)
        {
            var reconciled = CatalogReconciliation.Apply(garage, overrides, namesById, after, previousNamesById); var oldGarage = garage; var oldOverrides = overrides;
            garage = reconciled.Garage; overrides = reconciled.Overrides;
            try { Persist(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { garage = oldGarage; overrides = oldOverrides; matchWarning = NativeLocalization.Text("native.reconcileSaveFailed", ("error", ex.Message)); }
        }
        await UpdateBootstrap();
        var result = new { cars, added = after.Except(before).Count(), removed = before.Except(after).Count(), updatedAt = downloaded.UpdatedAt.ToString("g"), matchWarning };
        await web.CoreWebView2.ExecuteScriptAsync("window.catalogUpdated(" + JsonSerializer.Serialize(result, json) + ")"); await SendSnapshot();
        _ = RefreshCatalogPricesAsync();
    }

    private async Task<string> CaptureUiPreferencesAsync()
    {
        string result = await web.CoreWebView2.ExecuteScriptAsync("JSON.stringify(window.HorizonUiPreferenceBackup.capture())");
        return JsonSerializer.Deserialize<string>(result) ?? throw new InvalidDataException("UI preferences unavailable.");
    }

    private async Task SetBackupUiBusyAsync(bool value)
    {
        string result = await web.CoreWebView2.ExecuteScriptAsync("window.horizonBackupBusy?.(" + (value ? "true" : "false") + ")");
        if (value && result != "true") throw new InvalidOperationException("Backup status is unavailable.");
    }

    private async Task HideBackupUiBusyAsync()
    {
        if (closing || web.CoreWebView2 is null) return;
        try { await SetBackupUiBusyAsync(false); } catch (Exception ex) when (ex is COMException or InvalidOperationException or ObjectDisposedException) { }
    }

    // Called from the archive worker. The dispatcher remains free while awaiting that worker.
    private bool UiPreferencesUnchanged(string captured)
    {
        if (closing || Dispatcher.HasShutdownStarted) return false;
        return Dispatcher.InvokeAsync(async () => !closing && await CaptureUiPreferencesAsync() == captured).Task.Unwrap().GetAwaiter().GetResult();
    }

    private async Task StopSaveMonitorAsync()
    {
        watchGeneration++;
        var old = saveMonitor; saveMonitor = null;
        if (old is not null) await old.DisposeAsync();
    }

    private async Task RestartSaveMonitorAsync()
    {
        long generation = ++watchGeneration;
        var old = saveMonitor; saveMonitor = null;
        if (old is not null) await old.DisposeAsync();
        if (closing || generation != watchGeneration || !AppSettings.ReadOrDefault().WatchGarageChanges) return;
        IReadOnlyList<GarageDiscovery.SaveCandidate> candidates;
        try { candidates = await Task.Run(GarageDiscovery.FindProfiles); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        { if (!closing && generation == watchGeneration) await WatchStatusAsync(NativeLocalization.Text("watch.error", ("error", ex.Message))); return; }
        if (closing || generation != watchGeneration) return;
        if (candidates.Count != 1)
        {
            await WatchStatusAsync(NativeLocalization.Text(candidates.Count == 0 ? "watch.noProfile" : "watch.multiple")); return;
        }
        string path = candidates[0].Path;
        try
        {
            saveMonitor = new SaveChangeMonitor(path, TimeSpan.FromSeconds(2),
                token => Dispatcher.InvokeAsync(() => ImportWatchedSaveAsync(path, generation, token)).Task.Unwrap(),
                ex => { DiagnosticLog.Write(AppSettings.DataDirectory, "watch-garage", ex); _ = Dispatcher.BeginInvoke(new Action(async () => { if (!closing && generation == watchGeneration) await WatchStatusAsync(NativeLocalization.Text("watch.error", ("error", ex.Message))); })); });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        { await WatchStatusAsync(NativeLocalization.Text("watch.error", ("error", ex.Message))); return; }
        await WatchStatusAsync(NativeLocalization.Text("watch.active"));
    }

    private async Task ImportWatchedSaveAsync(string path, long generation, CancellationToken token)
    {
        while (busy) await Task.Delay(250, token);
        token.ThrowIfCancellationRequested();
        if (closing || generation != watchGeneration) return;
        busy = true;
        try
        {
            var stamp = await SaveStability.WaitAsync(path, token);
            var imported = await Task.Run(() => GarageReader.Read(path, GarageDiscovery.FindGameRoot(), cars), token);
            token.ThrowIfCancellationRequested();
            if (closing || generation != watchGeneration) return;
            if (SaveStability.Read(path) != stamp) throw new IOException(NativeLocalization.Text("native.autoSaveChanged"));
            garage = StateStore.CommitGarage(imported, overrides);
            await UpdateBootstrap(); await SendSnapshot(); await WatchStatusAsync(NativeLocalization.Text("watch.updated"));
        }
        finally { busy = false; }
    }

    private async void MessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        bool ownsBusy = false;
        string? messageType = null;
        try
        {
            if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var source) || source.Scheme != Uri.UriSchemeHttps || !string.Equals(source.Host, "horizon-archive.localhost", StringComparison.OrdinalIgnoreCase)) return;
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement; string? type = root.GetProperty("type").GetString(); messageType = type;
            if (type == "themeIcon")
            {
                string color = root.GetProperty("value").GetString() ?? "";
                if (!string.Equals(color, themeIconColor, StringComparison.OrdinalIgnoreCase))
                {
                    var renderedIcon = ThemeIconRenderer.Render(color);
                    tray?.SetThemeIcon(renderedIcon);
                    Icon = renderedIcon; themeIconSource = renderedIcon; themeIconColor = color;
                }
                return;
            }
            if (type == "contextPaste")
            {
                string? value;
                try { value = Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
                catch (System.Runtime.InteropServices.ExternalException) { value = null; }
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonContextPaste?.(" + JsonSerializer.Serialize(value) + ")");
                return;
            }
            if (backupOperation && type is not ("uiRestoreApplied" or "uiRestoreFailed" or "watchStart"))
            {
                string message = NativeLocalization.Text("native.backupBusy");
                if (type == "owned") { await SendSnapshot(); await SendError(message); }
                else if (type == "updateCatalog") await web.CoreWebView2.ExecuteScriptAsync("window.catalogFailed(" + JsonSerializer.Serialize(message) + ")");
                else if (type?.StartsWith("settings", StringComparison.Ordinal) == true) await web.CoreWebView2.ExecuteScriptAsync("window.horizonSettingsError?.(" + JsonSerializer.Serialize(message) + ")");
                else await SendError(message);
                return;
            }
            if (type == "uiRestoreApplied")
            {
                string digest = root.GetProperty("digest").GetString() ?? "";
                if (PendingUiRestore.Acknowledge(AppSettings.DataDirectory, digest)) await UpdateBootstrap();
                return;
            }
            if (type == "uiRestoreFailed")
            {
                ArchiveDialog.Show(this, NativeLocalization.Text("native.uiRestoreFailed"), error: true);
                return;
            }
            if (type == "settingsRecover")
            {
                await StopSaveMonitorAsync();
                string? backup = AppSettings.Recover();
                ConfigureTray(false, "exit");
                NativeLocalization.Language = "ru"; RefreshCaptionLocalization();
                web.ZoomFactor = 1;
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonSettingsRecovered?.(" + JsonSerializer.Serialize(backup) + ")");
                return;
            }
            if (type == "settingsStorageInfo")
            {
                var info = await Task.Run(BackgroundLibrary.Measure);
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonStorageInfo?.(" + JsonSerializer.Serialize(new { path = AppSettings.DataDirectory, bytes = info.Bytes, count = info.Count, missing = info.Missing }, json) + ")"); return;
            }
            if (type == "settingsCacheInfo")
            {
                var result = await Task.Run(() => WebCacheMeasurement.Measure(AppSettings.WebProfileDirectory));
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCacheInfo?.(" + JsonSerializer.Serialize(new { bytes = result.Bytes, partial = result.Partial }, json) + ")"); return;
            }
            if (type == "settingsCacheClear")
            {
                if (busy) throw new InvalidOperationException(NativeLocalization.Text("native.autoBusy"));
                busy = true; ownsBusy = true;
                await web.CoreWebView2.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache);
                await Task.Run(GameImages.Reset);
                var result = await Task.Run(() => WebCacheMeasurement.Measure(AppSettings.WebProfileDirectory));
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCacheCleared?.(" + JsonSerializer.Serialize(new { bytes = result.Bytes, partial = result.Partial }, json) + ")"); return;
            }
            if (type == "settingsCatalogAuto")
            {
                string? value = root.GetProperty("value").GetString();
                if (!CatalogUpdateSchedule.IsValid(value)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.AutoUpdateCatalog = value!; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCatalogAutoSaved?.(" + JsonSerializer.Serialize(value) + ")"); return;
            }
            if (type is "settingsAutoBackup" or "settingsChooseAutoBackupDirectory" or "settingsResetAutoBackupDirectory" or "settingsResetAutoBackup")
            {
                var saved = AppSettings.Read();
                if (type == "settingsAutoBackup")
                {
                    int count = root.GetProperty("count").GetInt32();
                    if (count is < 1 or > 50) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                    saved.AutoBackupEnabled = root.GetProperty("enabled").GetBoolean(); saved.AutoBackupCount = count;
                }
                else if (type == "settingsChooseAutoBackupDirectory")
                {
                    var picker = new OpenFolderDialog { Title = NativeLocalization.Text("autoBackup.choose"), Multiselect = false };
                    if (picker.ShowDialog(this) == true) saved.AutoBackupDirectory = Path.GetFullPath(picker.FolderName);
                }
                else if (type == "settingsResetAutoBackup") { saved.AutoBackupEnabled = false; saved.AutoBackupCount = 5; saved.AutoBackupDirectory = null; }
                else saved.AutoBackupDirectory = null;
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonAutoBackupSaved?.(" + JsonSerializer.Serialize(new { enabled = saved.AutoBackupEnabled, count = saved.AutoBackupCount, directory = saved.AutoBackupDirectory }, json) + ")"); return;
            }
            if (type == "settingsOpenDataDirectory")
            {
                string directory = AppSettings.DataDirectory; Directory.CreateDirectory(directory);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = directory, UseShellExecute = true }); return;
            }
            if (type == "settingsOpenLogsDirectory")
            {
                string directory = DiagnosticLog.EnsureDirectory(AppSettings.DataDirectory);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = directory, UseShellExecute = true }); return;
            }
            if (type == "settingsExportSettings")
            {
                string contents = SettingsTransfer.Export(AppSettings.Read());
                var dialog = new SaveFileDialog { Filter = NativeLocalization.Text("settingsTransfer.filter"), FileName = "horizon-settings.json", AddExtension = true };
                if (dialog.ShowDialog(this) == true) { File.WriteAllText(dialog.FileName, contents, new System.Text.UTF8Encoding(false)); ArchiveDialog.Show(this, NativeLocalization.Text("settingsTransfer.exported")); }
                return;
            }
            if (type == "settingsResetCatalog")
            {
                var reset = SettingsReset.CreateCatalog(AppSettings.Read());
                AppSettings.Save(reset); await UpdateBootstrap(); web.CoreWebView2.Reload(); return;
            }
            if (type == "settingsResetRadar")
            {
                var reset = SettingsReset.CreateRadar(AppSettings.Read());
                AppSettings.Save(reset); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonClearRadarReference?.()");
                web.CoreWebView2.Reload(); return;
            }
            if (type == "settingsResetAppearance")
            {
                var reset = SettingsReset.CreateAppearance(AppSettings.Read());
                AppSettings.Save(reset); web.ZoomFactor = reset.ZoomFactor;
                await UpdateBootstrap(); web.CoreWebView2.Reload(); return;
            }
            if (type is "settingsResetAll" or "settingsResetGeneral")
            {
                if (busy) throw new InvalidOperationException(NativeLocalization.Text("native.autoBusy"));
                busy = true; ownsBusy = true; backupOperation = true;
                try
                {
                    var previous = AppSettings.Read();
                    AppSettings.Settings reset;
                    try
                    {
                        if (type == "settingsResetAll") await StopSaveMonitorAsync();
                        reset = SettingsReset.Commit(previous, new WindowsStartupStore(), Environment.ProcessPath ?? "", ConfigureTray, AppSettings.Save, generalOnly: type == "settingsResetGeneral");
                    }
                    catch (Exception original)
                    {
                        try { if (type == "settingsResetAll") await RestartSaveMonitorAsync(); }
                        catch (Exception recovery) { throw new AggregateException("Settings reset failed and the save monitor could not be restored.", original, recovery); }
                        throw;
                    }
                    NativeLocalization.Language = reset.Language; RefreshCaptionLocalization();
                    web.ZoomFactor = reset.ZoomFactor;
                    await UpdateBootstrap(); web.CoreWebView2.Reload(); return;
                }
                finally { backupOperation = false; }
            }
            if (type == "settingsImportSettings")
            {
                var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("settingsTransfer.filter"), CheckFileExists = true };
                if (dialog.ShowDialog(this) != true) return;
                if (new FileInfo(dialog.FileName).Length > 1024 * 1024) throw new InvalidDataException(NativeLocalization.Text("settingsTransfer.invalid"));
                var imported = SettingsTransfer.Prepare(File.ReadAllText(dialog.FileName, new System.Text.UTF8Encoding(false, true)), AppSettings.Read());
                if (imported.Theme.StartsWith("custom:", StringComparison.Ordinal) && (!Guid.TryParse(imported.Theme[7..], out var themeId) || !UserThemeStore.Read().Themes.Any(x => Guid.TryParse(x.Id, out var itemId) && itemId == themeId))) throw new InvalidDataException(NativeLocalization.Text("settingsTransfer.themeMissing"));
                if (imported.BackgroundId is not null && (BackgroundLibrary.Find(imported.BackgroundId) is not { } foundBackground || !File.Exists(BackgroundLibrary.AssetPath(foundBackground)))) throw new InvalidDataException(NativeLocalization.Text("settingsTransfer.backgroundMissing"));
                if (imported.SharedThemeBackground?.BackgroundId is { } sharedId && (BackgroundLibrary.Find(sharedId) is not { } sharedBackground || !File.Exists(BackgroundLibrary.AssetPath(sharedBackground)))) throw new InvalidDataException(NativeLocalization.Text("settingsTransfer.backgroundMissing"));
                if (!ArchiveDialog.Show(this, NativeLocalization.Text("settingsTransfer.confirm"), confirm: true)) return;
                await StopSaveMonitorAsync();
                bool oldMinimize = minimizeToTray; string oldClose = closeAction;
                try { ConfigureTray(imported.MinimizeToTray, imported.CloseAction); AppSettings.BackupAndSave(imported); }
                catch { ConfigureTray(oldMinimize, oldClose); await RestartSaveMonitorAsync(); throw; }
                NativeLocalization.Language = imported.Language; RefreshCaptionLocalization(); web.ZoomFactor = imported.ZoomFactor;
                await UpdateBootstrap(); web.CoreWebView2.Reload(); return;
            }
            if (type == "settingsExportLanguageTemplate")
            {
                var dialog = new SaveFileDialog { Filter = NativeLocalization.Text("settings.languageFileFilter"), FileName = "translation-template.json", AddExtension = true, DefaultExt = ".json" };
                if (dialog.ShowDialog(this) == true)
                {
                    File.WriteAllBytes(dialog.FileName, LanguageTemplate.Build(garage.SelectMany(car => car.Upgrades)));
                    ArchiveDialog.Show(this, NativeLocalization.Text("settings.languageTemplateSaved"));
                }
                return;
            }
            if (type == "settingsImportLanguage")
            {
                var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("settings.languageFileFilter"), CheckFileExists = true, Multiselect = false };
                if (dialog.ShowDialog(this) != true) return;
                var candidate = LocalizationImport.Read(dialog.FileName);
                string destination = LocalizationImport.Destination(AppSettings.DataDirectory, candidate);
                bool exists = File.Exists(destination);
                if (exists && !ArchiveDialog.Show(this, NativeLocalization.Text("languageImport.replaceConfirm", ("language", candidate.Language)), confirm: true)) return;
                var result = LocalizationImport.Install(AppSettings.DataDirectory, candidate, exists);
                ArchiveDialog.Show(this, NativeLocalization.Text(result.PreviousCopy is null ? "languageImport.success" : "languageImport.successBackup", ("language", candidate.Language), ("path", result.PreviousCopy)));
                return;
            }
            if (type == "settingsLanguage")
            {
                string language = root.GetProperty("value").GetString() ?? "ru";
                if (!AppSettings.IsLanguageAvailable(language)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.Language = language; AppSettings.Save(saved);
                NativeLocalization.Language = language; RefreshCaptionLocalization();
                await UpdateBootstrap();
                web.CoreWebView2.Reload();
                return;
            }
            if (type == "settingsTheme")
            {
                string theme = root.GetProperty("value").GetString() ?? "horizon";
                if (!AppSettings.IsThemeReference(theme)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                UserThemeStore.Theme? selectedTheme = null;
                if (theme.StartsWith("custom:", StringComparison.Ordinal))
                {
                    var id = Guid.Parse(theme[7..]);
                    selectedTheme = UserThemeStore.Read().Themes.FirstOrDefault(candidate => Guid.TryParse(candidate.Id, out var itemId) && itemId == id) ?? throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                }
                var saved = AppSettings.Read(); saved.Theme = theme;
                ThemeBackgroundState.Apply(saved, selectedTheme);
                if (saved.BackgroundId is { } selectedId && (BackgroundLibrary.Find(selectedId) is not { } selectedItem || !File.Exists(BackgroundLibrary.AssetPath(selectedItem)))) throw new InvalidDataException(NativeLocalization.Text("background.invalid"));
                AppSettings.Save(saved);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeSaved?.(" + JsonSerializer.Serialize(theme) + "," + JsonSerializer.Serialize(saved.SharedThemeBackground, json) + ")");
                return;
            }
            if (type == "settingsThemeBackgroundMode")
            {
                string? mode = root.GetProperty("value").GetString();
                if (mode is not ("theme" or "shared" or "default")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read();
                UserThemeStore.Theme? selectedTheme = null;
                if (saved.Theme.StartsWith("custom:", StringComparison.Ordinal) && Guid.TryParse(saved.Theme[7..], out var themeId))
                    selectedTheme = UserThemeStore.Read().Themes.FirstOrDefault(candidate => Guid.TryParse(candidate.Id, out var itemId) && itemId == themeId);
                if (saved.Theme.StartsWith("custom:", StringComparison.Ordinal) && selectedTheme is null) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                saved.ThemeBackgroundMode = mode;
                ThemeBackgroundState.Apply(saved, selectedTheme);
                if (saved.BackgroundId is { } selectedId && (BackgroundLibrary.Find(selectedId) is not { } selectedItem || !File.Exists(BackgroundLibrary.AssetPath(selectedItem)))) throw new InvalidDataException(NativeLocalization.Text("background.invalid"));
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeBackgroundModeSaved?.(" + JsonSerializer.Serialize(saved, json) + ")"); return;
            }
            if (type == "settingsCustomThemeSave")
            {
                var theme = root.GetProperty("theme").Deserialize<UserThemeStore.Theme>(json) ?? throw new InvalidDataException("Invalid custom theme.");
                if (root.TryGetProperty("captureBackground", out var capture) && capture.ValueKind == JsonValueKind.True)
                {
                    if (!Guid.TryParse(theme.Id, out var themeId) || UserThemeStore.Read().Themes.Any(existing => Guid.TryParse(existing.Id, out var existingId) && existingId == themeId)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                    var current = AppSettings.Read();
                    if (current.BackgroundId is not null)
                    {
                        var item = BackgroundLibrary.Find(current.BackgroundId);
                        if (item is null || !File.Exists(BackgroundLibrary.AssetPath(item))) throw new InvalidDataException(NativeLocalization.Text("background.invalid"));
                    }
                    theme.BackgroundId = current.BackgroundId;
                    theme.Appearance = ThemePackageTransfer.FromBackgroundOptions(current.Background, current.CarPreview, current.PartPreview, current.SolidBackgroundColor);
                }
                var result = UserThemeStore.Upsert(theme);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCustomThemesUpdated?.(" + JsonSerializer.Serialize(result.Themes, json) + ")");
                return;
            }
            if (type == "settingsCustomThemeUpdateBackground")
            {
                string id = root.GetProperty("id").GetString() ?? "";
                var current = AppSettings.Read();
                if (!Guid.TryParse(id, out var requestedId) || !current.Theme.StartsWith("custom:", StringComparison.Ordinal) || !Guid.TryParse(current.Theme[7..], out var activeId) || activeId != requestedId)
                    throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                if (current.BackgroundId is { } backgroundId && (BackgroundLibrary.Find(backgroundId) is not { } item || !File.Exists(BackgroundLibrary.AssetPath(item))))
                    throw new InvalidDataException(NativeLocalization.Text("background.invalid"));
                var result = UserThemeStore.UpdateBackground(id, current);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCustomThemesUpdated?.(" + JsonSerializer.Serialize(result.Themes, json) + ")"); return;
            }
            if (type == "settingsCustomThemeDelete")
            {
                string id = root.GetProperty("id").GetString() ?? "";
                string selected = AppSettings.Read().Theme;
                if (selected.StartsWith("custom:", StringComparison.Ordinal) && Guid.TryParse(selected[7..], out var selectedId) && Guid.TryParse(id, out var deletedId) && selectedId == deletedId)
                    throw new InvalidDataException(NativeLocalization.Text("error.activeThemeDelete"));
                var result = UserThemeStore.Delete(id);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCustomThemesUpdated?.(" + JsonSerializer.Serialize(result.Themes, json) + ")");
                return;
            }
            if (type == "settingsExportThemeJson")
            {
                string id = root.GetProperty("id").GetString() ?? "";
                if (!Guid.TryParse(id, out var themeId)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var theme = UserThemeStore.Read().Themes.FirstOrDefault(item => Guid.TryParse(item.Id, out var itemId) && itemId == themeId) ?? throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                string contents = ThemeColorsJson.Export(theme);
                var dialog = new SaveFileDialog { Filter = NativeLocalization.Text("themeJson.filter"), FileName = "horizon-colors.json", AddExtension = true };
                if (dialog.ShowDialog(this) != true) { await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeOperationFinished?.(false)"); return; }
                File.WriteAllText(dialog.FileName, contents, new System.Text.UTF8Encoding(false));
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeOperationFinished?.(true)"); return;
            }
            if (type == "settingsImportThemeJson")
            {
                var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("themeJson.filter"), CheckFileExists = true };
                if (dialog.ShowDialog(this) != true) { await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeOperationFinished?.(false)"); return; }
                if (new FileInfo(dialog.FileName).Length > 128 * 1024) throw new InvalidDataException(NativeLocalization.Text("themePackage.invalidSize"));
                var theme = ThemeColorsJson.Import(File.ReadAllText(dialog.FileName, new System.Text.UTF8Encoding(false, true)));
                if (!ArchiveDialog.Show(this, NativeLocalization.Text("themePackage.importConfirm", ("name", theme.Name)), confirm: true)) { await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeOperationFinished?.(false)"); return; }
                var result = UserThemeStore.Upsert(theme); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCustomThemesUpdated?.(" + JsonSerializer.Serialize(result.Themes, json) + ")"); return;
            }
            if (type == "settingsExportThemePackage")
            {
                if (busy) throw new InvalidOperationException(NativeLocalization.Text("native.autoBusy"));
                busy = true; ownsBusy = true;
                string id = root.GetProperty("id").GetString() ?? "";
                if (!Guid.TryParse(id, out var themeId)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var theme = UserThemeStore.Read().Themes.FirstOrDefault(item => Guid.TryParse(item.Id, out var itemId) && itemId == themeId) ?? throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                string encoded = root.GetProperty("preview").GetString() ?? "";
                bool includeMedia = !root.TryGetProperty("includeMedia", out var mediaOption) || mediaOption.ValueKind != JsonValueKind.False;
                bool includePreviews = !root.TryGetProperty("includePreviews", out var previewsOption) || previewsOption.ValueKind != JsonValueKind.False;
                theme = ThemePackageTransfer.SelectExportContent(theme, includeMedia, includePreviews);
                if (encoded.Length > 3_000_000) throw new InvalidDataException(NativeLocalization.Text("themePackage.invalidSize"));
                byte[] preview = Convert.FromBase64String(encoded);
                var dialog = new SaveFileDialog { Filter = NativeLocalization.Text("themePackage.filter"), FileName = "horizon-theme.hatheme", AddExtension = true };
                if (dialog.ShowDialog(this) != true) { await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeOperationFinished?.(false)"); return; }
                string tempPackage = dialog.FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try { await Task.Run(() => { using (var output = File.Create(tempPackage)) ThemePackageTransfer.ExportStream(theme, preview, output); File.Move(tempPackage, dialog.FileName, overwrite: true); }); }
                finally { if (File.Exists(tempPackage)) File.Delete(tempPackage); }
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeOperationFinished?.(true)"); return;
            }
            if (type == "settingsImportThemePackage")
            {
                if (busy) throw new InvalidOperationException(NativeLocalization.Text("native.autoBusy"));
                busy = true; ownsBusy = true;
                var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("themePackage.filter"), CheckFileExists = true };
                if (dialog.ShowDialog(this) != true) { await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeOperationFinished?.(false)"); return; }
                using var archive = System.IO.Compression.ZipFile.OpenRead(dialog.FileName);
                var contents = ThemePackageStreaming.Inspect(archive);
                string confirmKey = contents.MediaName is not null || contents.Package.Appearance != new ThemePackage.Appearance() ? "themePackage.importMediaConfirm" : "themePackage.importConfirm";
                if (!ArchiveDialog.Show(this, NativeLocalization.Text(confirmKey, ("name", contents.Package.Metadata.Name)), confirm: true)) { await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeOperationFinished?.(false)"); return; }
                var result = await Task.Run(() => ThemePackageTransfer.InstallStream(contents, archive));
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonBackgroundsUpdated?.(" + JsonSerializer.Serialize(BackgroundLibrary.Describe(BackgroundLibrary.Read()), json) + ")");
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCustomThemesUpdated?.(" + JsonSerializer.Serialize(result.Themes, json) + ")");
                return;
            }
            if (type == "settingsImportExampleBackground")
            {
                if (busy) throw new InvalidOperationException(NativeLocalization.Text("native.autoBusy"));
                busy = true; ownsBusy = true;
                string kind = root.GetProperty("value").GetString() ?? "";
                string filename = kind switch { "image" => "horizon-example.png", "video" => "horizon-example.mp4", _ => throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid")) };
                string examplePath = Path.Combine(AppContext.BaseDirectory, "Assets", "Examples", filename);
                var item = await Task.Run(() => {
                    using var original = File.OpenRead(examplePath);
                    byte[] expected = System.Security.Cryptography.SHA256.HashData(original);
                    foreach (var candidate in BackgroundLibrary.Read().Items.Where(x => x.Extension == Path.GetExtension(filename))) {
                        string path = BackgroundLibrary.AssetPath(candidate);
                        if (!File.Exists(path) || new FileInfo(path).Length != original.Length) continue;
                        using var current = File.OpenRead(path);
                        if (System.Security.Cryptography.SHA256.HashData(current).SequenceEqual(expected)) return candidate;
                    }
                    return BackgroundLibrary.Import(examplePath);
                });
                var examples = BackgroundLibrary.Describe(BackgroundLibrary.Read());
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonBackgroundsUpdated?.(" + JsonSerializer.Serialize(examples, json) + ");window.horizonExampleBackgroundImported?.(" + JsonSerializer.Serialize(item.Id, json) + ")"); return;
            }
            if (type == "settingsDropBackground")
            {
                if (busy) throw new InvalidOperationException(NativeLocalization.Text("native.autoBusy"));
                busy = true; ownsBusy = true;
                if (e.AdditionalObjects.Count != 1) throw new InvalidDataException(NativeLocalization.Text("background.dropOne"));
                string? droppedPath = e.AdditionalObjects[0] switch { CoreWebView2File file => file.Path, FileInfo file => file.FullName, _ => null };
                if (string.IsNullOrWhiteSpace(droppedPath)) throw new InvalidDataException(NativeLocalization.Text("background.dropOne"));
                _ = await Task.Run(() => BackgroundLibrary.Import(droppedPath));
                var items = BackgroundLibrary.Describe(BackgroundLibrary.Read());
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonBackgroundsUpdated?.(" + JsonSerializer.Serialize(items, json) + ")"); return;
            }
            if (type == "settingsChooseBackground")
            {
                if (busy) throw new InvalidOperationException(NativeLocalization.Text("native.autoBusy"));
                busy = true; ownsBusy = true;
                var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("background.filter"), CheckFileExists = true };
                if (dialog.ShowDialog(this) != true) { await web.CoreWebView2.ExecuteScriptAsync("window.horizonBackgroundImportFinished?.()"); return; }
                _ = await Task.Run(() => BackgroundLibrary.Import(dialog.FileName));
                var items = BackgroundLibrary.Describe(BackgroundLibrary.Read());
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonBackgroundsUpdated?.(" + JsonSerializer.Serialize(items, json) + ")"); return;
            }
            if (type == "settingsRemoveBackground")
            {
                string id = root.GetProperty("value").GetString() ?? "";
                if (Guid.TryParse(id, out var selectedBackground) && UserThemeStore.Read().Themes.Any(theme => Guid.TryParse(theme.BackgroundId, out var themeBackground) && themeBackground == selectedBackground))
                    throw new InvalidDataException(NativeLocalization.Text("background.usedByTheme"));
                var saved = AppSettings.Read();
                if (Guid.TryParse(id, out var deleting) && Guid.TryParse(saved.SharedThemeBackground?.BackgroundId, out var shared) && deleting == shared) throw new InvalidDataException(NativeLocalization.Text("background.usedByTheme"));
                BackgroundLibrary.Remove(id, saved.BackgroundId);
                var items = BackgroundLibrary.Describe(BackgroundLibrary.Read());
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonBackgroundsUpdated?.(" + JsonSerializer.Serialize(items, json) + ")"); return;
            }
            if (type == "settingsSetBackground")
            {
                string? id = root.GetProperty("value").ValueKind == JsonValueKind.Null ? null : root.GetProperty("value").GetString();
                if (id is not null)
                {
                    var item = BackgroundLibrary.Find(id);
                    if (item is null || !File.Exists(BackgroundLibrary.AssetPath(item))) throw new InvalidDataException(NativeLocalization.Text("background.invalid"));
                    id = item.Id;
                }
                var saved = AppSettings.Read(); ThemeBackgroundState.CaptureSharedBeforeThemeEdit(saved); saved.BackgroundId = id; saved.SolidBackgroundColor = null; AppSettings.Save(saved);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeSharedBackgroundChanged?.(" + JsonSerializer.Serialize(saved.SharedThemeBackground, json) + ");window.horizonBackgroundSaved?.(" + JsonSerializer.Serialize(id) + ")"); return;
            }
            if (type == "settingsSolidBackground")
            {
                string? color = root.GetProperty("value").GetString();
                if (color is null || !AppSettings.IsSolidBackgroundValid(color)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); ThemeBackgroundState.CaptureSharedBeforeThemeEdit(saved); saved.BackgroundId = null; saved.SolidBackgroundColor = color; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeSharedBackgroundChanged?.(" + JsonSerializer.Serialize(saved.SharedThemeBackground, json) + ");window.horizonSolidBackgroundSaved?.(" + JsonSerializer.Serialize(color) + ")"); return;
            }
            if (type == "settingsResetBackground")
            {
                var saved = AppSettings.Read(); saved.BackgroundId = null; saved.SolidBackgroundColor = null; saved.Background = new AppSettings.BackgroundOptions(); saved.SharedThemeBackground = null; saved.ThemeBackgroundMode = "theme"; AppSettings.Save(saved);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonBackgroundResetSaved?.()"); return;
            }
            if (type == "settingsBackgroundOptions")
            {
                var options = root.GetProperty("options").Deserialize<AppSettings.BackgroundOptions>(json) ?? throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                if (!AppSettings.IsBackgroundValid(options)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); ThemeBackgroundState.CaptureSharedBeforeThemeEdit(saved); options.Extra = saved.Background.Extra; saved.Background = options; AppSettings.Save(saved);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeSharedBackgroundChanged?.(" + JsonSerializer.Serialize(saved.SharedThemeBackground, json) + ");window.horizonBackgroundOptionsSaved?.(" + JsonSerializer.Serialize(options, json) + ")"); return;
            }
            if (type == "settingsResetPreviewBackgrounds")
            {
                var saved = AppSettings.Read(); saved.CarPreview = new(); saved.PartPreview = new(); AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonPreviewBackgroundsReset?.()"); return;
            }
            if (type == "settingsPreviewBackground")
            {
                string? section = root.GetProperty("section").GetString();
                if (section is not ("car" or "part")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var value = root.GetProperty("value").Deserialize<AppSettings.PreviewBackground>(json);
                if (!AppSettings.IsPreviewBackgroundValid(value)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read();
                ThemeBackgroundState.CaptureSharedBeforeThemeEdit(saved);
                value!.Extra = section == "car" ? saved.CarPreview.Extra : saved.PartPreview.Extra;
                if (section == "car") saved.CarPreview = value; else saved.PartPreview = value;
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonThemeSharedBackgroundChanged?.(" + JsonSerializer.Serialize(saved.SharedThemeBackground, json) + ");window.horizonPreviewBackgroundSaved?.(" + JsonSerializer.Serialize(section) + "," + JsonSerializer.Serialize(value, json) + ")"); return;
            }
            if (type == "settingsRememberViews")
            {
                bool enabled = root.GetProperty("value").GetBoolean();
                string? catalog = root.GetProperty("catalog").GetString(), garage = root.GetProperty("garage").GetString();
                if (catalog is not ("table" or "cards") || garage is not ("table" or "cards")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.RememberViews = enabled;
                if (enabled) { saved.LastCatalogView = catalog; saved.LastGarageView = garage; }
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonRememberViewsSaved?.(" + (enabled ? "true" : "false") + ")"); return;
            }
            if (type == "settingsLastView")
            {
                string? section = root.GetProperty("section").GetString(), value = root.GetProperty("value").GetString();
                if (section is not ("catalog" or "garage") || value is not ("table" or "cards")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read();
                if (saved.RememberViews) { if (section == "catalog") saved.LastCatalogView = value; else saved.LastGarageView = value; AppSettings.Save(saved); await UpdateBootstrap(); }
                return;
            }
            if (type == "settingsResourceSaving")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.ResourceSaving = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonResourceSavingSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsShortcuts")
            {
                var bindings = root.GetProperty("value").Deserialize<Dictionary<string, ShortcutBindings.Binding?>>(json);
                if (!ShortcutBindings.IsValid(bindings)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.Shortcuts = bindings!; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonShortcutsSaved?.(" + JsonSerializer.Serialize(bindings, json) + ")"); return;
            }
            if (type is "settingsChooseProfile" or "settingsClearProfile")
            {
                if (busy) throw new InvalidOperationException(NativeLocalization.Text("native.autoBusy"));
                busy = true; ownsBusy = true;
                var saved = AppSettings.Read();
                if (type == "settingsChooseProfile")
                {
                    var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("native.saveFilter"), CheckFileExists = true };
                    if (dialog.ShowDialog(this) == true)
                    {
                        var candidate = await Task.Run(() => GarageDiscovery.InspectSelected(dialog.FileName));
                        if (candidate is null) throw new InvalidDataException(NativeLocalization.Text("native.selectedProfileInvalid"));
                        saved.ProfilePath = candidate.Path;
                    }
                }
                else saved.ProfilePath = null;
                AppSettings.Save(saved); saveCandidates = Array.Empty<GarageDiscovery.SaveCandidate>(); await UpdateBootstrap();
                if (saved.WatchGarageChanges) await RestartSaveMonitorAsync();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonProfileSourceSaved?.(" + JsonSerializer.Serialize(saved.ProfilePath) + ")"); return;
            }
            if (type == "settingsAutoRefreshGarage")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.AutoRefreshGarageOnStartup = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonAutoGarageSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsWatchGarage")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.WatchGarageChanges = value; AppSettings.Save(saved); await UpdateBootstrap();
                await RestartSaveMonitorAsync();
                if (!value) await WatchStatusAsync(NativeLocalization.Text("watch.off"));
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonWatchGarageSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "watchStart") { await RestartSaveMonitorAsync(); return; }
            if (type == "settingsLengthUnit")
            {
                string? value = root.GetProperty("value").GetString();
                if (!AppSettings.IsLengthUnitValid(value)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.LengthUnit = value!;
                if (!UnitPreferences.IsValid(saved.Units, saved.LengthUnit)) saved.Units.Preset = "custom";
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonLengthUnitSaved?.(" + JsonSerializer.Serialize(value) + ");window.horizonUnitsSaved?.(" + JsonSerializer.Serialize(saved.Units, json) + "," + JsonSerializer.Serialize(value) + ")"); return;
            }
            if (type == "settingsUnits")
            {
                var preferences = root.GetProperty("value").Deserialize<UnitPreferences>(json);
                string? length = root.GetProperty("lengthUnit").GetString();
                if (!UnitPreferences.IsValid(preferences, length)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read();
                if (saved.Units.Extra is not null) { preferences!.Extra ??= new(); foreach (var (key, extra) in saved.Units.Extra) preferences.Extra.TryAdd(key, extra); }
                saved.Units = preferences!; saved.LengthUnit = length!; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonUnitsSaved?.(" + JsonSerializer.Serialize(saved.Units, json) + "," + JsonSerializer.Serialize(length) + ")"); return;
            }
            if (type == "settingsCornerStyle")
            {
                string? value = root.GetProperty("value").GetString();
                if (!AppSettings.IsCornerStyleValid(value)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.CornerStyle = value!; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCornerStyleSaved?.(" + JsonSerializer.Serialize(value) + ")"); return;
            }
            if (type == "settingsShowZoomNotice")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.ShowZoomNotice = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonShowZoomNoticeSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsInterfaceAnimations")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.InterfaceAnimations = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonInterfaceAnimationsSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsTextSize")
            {
                string? value = root.GetProperty("value").GetString();
                if (!AppSettings.IsTextSizeValid(value)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.TextSize = value!; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonTextSizeSaved?.(" + JsonSerializer.Serialize(value) + ")"); return;
            }
            if (type == "settingsDensity")
            {
                string? value = root.GetProperty("value").GetString();
                if (!AppSettings.IsDensityValid(value)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.Density = value!; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonDensitySaved?.(" + JsonSerializer.Serialize(value) + ")"); return;
            }
            if (type == "settingsRememberScroll")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.RememberScroll = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonRememberScrollSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsRememberSorting")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.RememberSorting = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonRememberSortingSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsRememberFilters")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.RememberFilters = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonRememberFiltersSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsRadarStyle")
            {
                string? fill = root.GetProperty("fill").GetString(); double opacity = root.GetProperty("opacity").GetDouble(), width = root.GetProperty("width").GetDouble();
                if (!AppSettings.IsRadarStyleValid(fill, opacity, width)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.RadarFill = fill!; saved.RadarFillOpacity = opacity; saved.RadarLineWidth = width; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonRadarStyleSaved?.(" + JsonSerializer.Serialize(new { fill, opacity, width }, json) + ")"); return;
            }
            if (type == "settingsRadarOption")
            {
                string? section = root.GetProperty("section").GetString(); bool value = root.GetProperty("value").GetBoolean();
                if (section is not ("scale" or "best" or "stock" or "reference")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read();
                switch (section) { case "scale": saved.RadarShowScale = value; break; case "best": saved.RadarHighlightBest = value; break; case "stock": saved.RadarShowStock = value; break; case "reference": saved.RadarRememberReference = value; break; }
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonRadarOptionSaved?.(" + JsonSerializer.Serialize(section) + "," + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsShowImages")
            {
                string? section = root.GetProperty("section").GetString(); bool value = root.GetProperty("value").GetBoolean();
                if (section is not ("liveries" or "upgrades")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); if (section == "liveries") saved.ShowLiveries = value; else saved.ShowUpgradeImages = value;
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonImageOptionSaved?.(" + JsonSerializer.Serialize(section) + "," + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsCardColumns")
            {
                string? value = root.GetProperty("value").GetString();
                if (value is null || !AppSettings.IsCardColumnsValid(value)) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.CardColumns = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonCardColumnsSaved?.(" + JsonSerializer.Serialize(value) + ")"); return;
            }
            if (type == "settingsDefaultView")
            {
                string? section = root.GetProperty("section").GetString(), value = root.GetProperty("value").GetString();
                if (section is not ("catalog" or "garage") || value is not ("table" or "cards")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); if (section == "catalog") saved.CatalogView = value; else saved.GarageView = value;
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonDefaultViewSaved?.(" + JsonSerializer.Serialize(section) + "," + JsonSerializer.Serialize(value) + ")"); return;
            }
            if (type == "settingsLastTab")
            {
                string? tab = root.GetProperty("value").GetString();
                if (tab is not ("catalog" or "garage" or "stats")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); if (saved.LastTab != tab) { saved.LastTab = tab; AppSettings.Save(saved); await UpdateBootstrap(); } return;
            }
            if (type == "settingsStartupRegistration")
            {
                bool enabled = root.GetProperty("enabled").GetBoolean();
                var result = StartupRegistration.Set(new WindowsStartupStore(), Environment.ProcessPath ?? "", enabled);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonStartupRegistrationSaved?.(" + JsonSerializer.Serialize(result, json) + ")"); return;
            }
            if (type == "settingsTray")
            {
                bool minimize = root.GetProperty("minimize").GetBoolean();
                string? action = root.GetProperty("closeAction").GetString();
                if (action is not ("exit" or "tray")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                bool oldMinimize = minimizeToTray; string oldAction = closeAction;
                try
                {
                    ConfigureTray(minimize, action);
                    var saved = AppSettings.Read(); saved.MinimizeToTray = minimize; saved.CloseAction = action; AppSettings.Save(saved);
                }
                catch { ConfigureTray(oldMinimize, oldAction); throw; }
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonTraySettingsSaved?.(" + JsonSerializer.Serialize(new { minimize, closeAction = action }, json) + ")"); return;
            }
            if (type == "settingsTableColumns")
            {
                string? section = root.GetProperty("section").GetString();
                var config = root.GetProperty("value").Deserialize<TableColumnConfig>(json);
                if (section is not ("catalog" or "garage") || config?.IsValid() != true) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read();
                if (section == "catalog") saved.CatalogColumns = config; else saved.GarageColumns = config;
                AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonTableColumnsSaved?.(" + JsonSerializer.Serialize(section) + "," + JsonSerializer.Serialize(config, json) + ")"); return;
            }
            if (type == "settingsGroupGarageModels")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.GroupGarageModels = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonGarageGroupingSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsRememberWindow")
            {
                bool value = root.GetProperty("value").GetBoolean();
                var saved = AppSettings.Read(); saved.RememberWindow = value; AppSettings.Save(saved); await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonRememberWindowSaved?.(" + (value ? "true" : "false") + ")"); return;
            }
            if (type == "settingsStartupTab")
            {
                string? value = root.GetProperty("value").GetString();
                if (value is not ("catalog" or "garage" or "stats" or "last")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                var saved = AppSettings.Read(); saved.StartupTab = value;
                if (value == "last")
                {
                    string? tab = root.GetProperty("lastTab").GetString();
                    if (tab is not ("catalog" or "garage" or "stats")) throw new InvalidDataException(NativeLocalization.Text("error.settingsInvalid"));
                    saved.LastTab = tab;
                }
                AppSettings.Save(saved);
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonStartupTabSaved?.(" + JsonSerializer.Serialize(value) + ")");
                await UpdateBootstrap(); return;
            }
            if (type == "settingsZoom")
            {
                var value = root.GetProperty("value").GetDouble();
                if (!double.IsFinite(value) || value < .25 || value > 5) throw new InvalidDataException(NativeLocalization.Text("native.invalidZoom"));
                web.ZoomFactor = value;
                // Programmatic WebView2 zoom does not reliably raise ZoomFactorChanged.
                var saved = AppSettings.Read(); saved.ZoomFactor = web.ZoomFactor; AppSettings.Save(saved);
                await UpdateBootstrap();
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonZoomChanged?.(" + JsonSerializer.Serialize(web.ZoomFactor) + ")"); return;
            }
            if (type == "owned")
            {
                var desired = root.GetProperty("names").EnumerateArray().Select(x => x.GetString()).Where(x => x is not null).Cast<string>().ToHashSet(StringComparer.Ordinal);
                var current = EffectiveOwned().ToHashSet(StringComparer.Ordinal);
                foreach (string name in desired.Except(current)) overrides[name] = true;
                foreach (string name in current.Except(desired)) overrides[name] = false;
                Persist(); await UpdateBootstrap(); return;
            }
            if (busy) { if (type == "autoRefresh") await SendError(NativeLocalization.Text("native.autoBusy")); else if (type == "updateCatalog") await web.CoreWebView2.ExecuteScriptAsync("window.catalogFailed(" + JsonSerializer.Serialize(NativeLocalization.Text("native.autoBusy")) + ")"); return; }
            if (type == "chooseGame")
            {
                var dialog = new OpenFolderDialog { Title = NativeLocalization.Text("native.chooseGame"), Multiselect = false };
                if (dialog.ShowDialog(this) != true) return;
                string selectedRoot = AppSettings.SetGameDirectory(dialog.FolderName);
                GameImages.Reset(); catalogCarIds = null;
                await SendSnapshot();
                _ = RefreshCatalogPricesAsync();
                ArchiveDialog.Show(this, NativeLocalization.Text("native.gameSaved", ("path", selectedRoot)));
                return;
            }
            if (type == "importBrowser")
            {
                var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("native.oldSiteFilter"), CheckFileExists = true };
                if (dialog.ShowDialog(this) != true) return;
                var restored = BrowserTransfer.Read(File.ReadAllText(dialog.FileName));
                if (!ArchiveDialog.Show(this, NativeLocalization.Text("native.browserConfirm", ("garage", restored.Garage.Count), ("owned", restored.Owned.Count)), confirm: true)) return;
                StateStore.Save(restored);
                garage = restored.Garage; overrides = new(restored.Overrides!, StringComparer.Ordinal);
                await UpdateBootstrap(); await SendSnapshot();
                ArchiveDialog.Show(this, NativeLocalization.Text("native.browserDone"));
                return;
            }
            if (type == "exportBackup")
            {
                var dialog = new SaveFileDialog { Filter = NativeLocalization.Text("native.fullBackupFilter"), FileName = "horizon-archive-backup.habackup", AddExtension = true, DefaultExt = ".habackup" };
                if (dialog.ShowDialog(this) == true)
                {
                    busy = true; ownsBusy = true; backupOperation = true;
                    try
                    {
                        await SetBackupUiBusyAsync(true);
                        await StopSaveMonitorAsync();
                        string ui = await CaptureUiPreferencesAsync();
                        var state = new StateStore.State(2, DateTimeOffset.Now, EffectiveOwned(), garage.ToList(), new(overrides, StringComparer.Ordinal));
                        var settings = AppSettings.Read();
                        await Task.Run(() => ApplicationBackupOperations.Export(dialog.FileName, state, settings, ui, liveSettings: AppSettings.Read, uiUnchanged: () => UiPreferencesUnchanged(ui)));
                        ArchiveDialog.Show(this, NativeLocalization.Text("native.backupSaved"));
                    }
                    finally { await HideBackupUiBusyAsync(); backupOperation = false; if (!closing) await RestartSaveMonitorAsync(); }
                }
                return;
            }
            if (type == "importBackup")
            {
                var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("native.allBackupFilter"), CheckFileExists = true };
                if (dialog.ShowDialog(this) != true) return;
                busy = true; ownsBusy = true; backupOperation = true;
                string? stage = null; ApplicationBackupPreparation.Prepared? prepared = null;
                try
                {
                    await SetBackupUiBusyAsync(true);
                    await StopSaveMonitorAsync();
                    using var input = new FileStream(dialog.FileName, FileMode.Open, FileAccess.Read, FileShare.Read);
                    byte[] header = new byte[4]; int headerLength = input.Read(header); input.Position = 0;
                    bool zip = headerLength == 4 && header[0] == 0x50 && header[1] == 0x4b;
                    if (!zip)
                    {
                        if (input.Length > 64L * 1024 * 1024) throw new InvalidDataException("Backup exceeds size limit.");
                        using var reader = new StreamReader(input, new System.Text.UTF8Encoding(false, true));
                        var restored = StateStore.ImportBackup(await reader.ReadToEndAsync());
                        if (!ArchiveDialog.Show(this, NativeLocalization.Text("native.backupConfirm", ("garage", restored.Garage.Count), ("owned", restored.Overrides!.Count)), confirm: true)) return;
                        StateStore.Save(restored); garage = restored.Garage; overrides = new(restored.Overrides!, StringComparer.Ordinal);
                        await UpdateBootstrap(); await SendSnapshot(); ArchiveDialog.Show(this, NativeLocalization.Text("native.backupRestored")); return;
                    }
                    string dataRoot = Path.GetFullPath(AppSettings.DataDirectory); Directory.CreateDirectory(dataRoot);
                    stage = Path.Combine(dataRoot, "restore-stage-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(stage);
                    var current = AppSettings.Read();
                    prepared = await Task.Run(() => ApplicationBackupOperations.PrepareRestore(input, current, stage));
                    if (!ArchiveDialog.Show(this, NativeLocalization.Text("native.fullBackupConfirm", ("garage", prepared.Inspection.Garage.Garage.Count)), confirm: true)) return;
                    string recovery = RestoreStartupRecovery.PrepareSlot(dataRoot);
                    await Task.Run(() => ApplicationBackupOperations.CommitRestore(prepared, stage, dataRoot, recovery));
                    ArchiveDialog.Show(this, NativeLocalization.Text("native.fullBackupRestored"));
                    closeAfterRestore = true;
                    Close();
                }
                finally
                {
                    if (prepared is not null) foreach (var file in prepared.Files) { try { File.Delete(file.StagedPath); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
                    if (stage is not null && Directory.Exists(stage)) { try { Directory.Delete(stage); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
                    await HideBackupUiBusyAsync(); backupOperation = false; if (!closing) await RestartSaveMonitorAsync();
                }
                return;
            }
            if (type == "updateCatalog")
            {
                busy = true; ownsBusy = true;
                await UpdateCatalogAsync();
                return;
            }
            string? path = null;
            if (type == "chooseSave")
            {
                var dialog = new OpenFileDialog { Filter = NativeLocalization.Text("native.saveFilter"), CheckFileExists = true };
                if (dialog.ShowDialog(this) != true) return;
                path = dialog.FileName;
            }
            else if (type is "refresh" or "autoRefresh")
            {
                busy = true; ownsBusy = true;
                var profiles = await Task.Run(GarageDiscovery.FindProfiles);
                saveCandidates = profiles;
                if (profiles.Count == 0) { await web.CoreWebView2.ExecuteScriptAsync("window.horizonProfiles([])"); return; }
                if (profiles.Count > 1)
                {
                    var candidates = profiles.Select((p, index) => new { index, p.Source, p.Path, modified = p.Modified.ToString("g"), p.Recommended });
                    await web.CoreWebView2.ExecuteScriptAsync("window.horizonProfiles(" + JsonSerializer.Serialize(candidates, json) + ")");
                    return;
                }
                path = profiles[0].Path;
            }
            else if (type == "importFound")
            {
                int selected = root.GetProperty("index").GetInt32();
                if (selected < 0 || selected >= saveCandidates.Count) throw new InvalidDataException(NativeLocalization.Text("native.profileUnavailable"));
                path = saveCandidates[selected].Path;
            }
            if (path is not null)
            {
                busy = true; ownsBusy = true;
                var stamp = type == "autoRefresh" ? await SaveStability.WaitAsync(path) : (SaveStability.Stamp?)null;
                var imported = await Task.Run(() => GarageReader.Read(path, GarageDiscovery.FindGameRoot(), cars));
                if (stamp.HasValue && SaveStability.Read(path) != stamp.Value) throw new IOException(NativeLocalization.Text("native.autoSaveChanged"));
                garage = StateStore.CommitGarage(imported, overrides); await UpdateBootstrap(); await SendSnapshot();
            }
        }
        catch (Exception ex)
        {
            string category = messageType switch { "exportBackup" => "backup-export", "importBackup" => "backup-import", "updateCatalog" => "catalog-update", "settingsCacheClear" or "settingsCacheInfo" => "cache", _ when messageType?.StartsWith("settings", StringComparison.Ordinal) == true => "settings", _ => "other" };
            DiagnosticLog.Write(AppSettings.DataDirectory, category, ex);
            if (e.WebMessageAsJson.Contains("updateCatalog", StringComparison.Ordinal))
                await web.CoreWebView2.ExecuteScriptAsync("window.catalogFailed(" + JsonSerializer.Serialize(ex.Message, json) + ")");
            else if (e.WebMessageAsJson.Contains("settings", StringComparison.Ordinal))
                await web.CoreWebView2.ExecuteScriptAsync("window.horizonSettingsError?.(" + JsonSerializer.Serialize(ex.Message) + ")");
            else if (e.WebMessageAsJson.Contains("chooseGame", StringComparison.Ordinal))
                ArchiveDialog.Show(this, NativeLocalization.Text("native.chooseGameFailed", ("error", ex.Message)), error: true);
            else if (messageType == "importBackup" && ex is InvalidDataException)
                ArchiveDialog.Show(this, NativeLocalization.Text("native.backupInvalid", ("error", ex.Message)), error: true);
            else if (e.WebMessageAsJson.Contains("importBackup", StringComparison.Ordinal) || e.WebMessageAsJson.Contains("exportBackup", StringComparison.Ordinal) || e.WebMessageAsJson.Contains("importBrowser", StringComparison.Ordinal))
                ArchiveDialog.Show(this, NativeLocalization.Text("native.backupFailed", ("error", ex.Message)), error: true);
            else await SendError(NativeLocalization.Text("native.error", ("error", ex.Message)));
        }
        finally { if (ownsBusy) busy = false; }
    }
    private async Task UpdateBootstrap()
    {
        if (bootstrapId is not null) web.CoreWebView2.RemoveScriptToExecuteOnDocumentCreated(bootstrapId);
        bootstrapId = await web.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync("window.HA_INITIAL=" + JsonSerializer.Serialize(Snapshot(), json) + ";");
    }
    private void Persist() => StateStore.Save(new StateStore.State(2, DateTimeOffset.Now, EffectiveOwned(), garage, overrides));
    private Task SendSnapshot() => web.CoreWebView2.ExecuteScriptAsync("window.horizonReceive(" + JsonSerializer.Serialize(Snapshot(), json) + ")");
    private Task SendError(string message) => web.CoreWebView2.ExecuteScriptAsync("window.horizonReceive(" + JsonSerializer.Serialize(new { error = message }, json) + ")");
}
