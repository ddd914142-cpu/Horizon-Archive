using System.Security.Cryptography;
using System.Text.Json;
using System.Buffers.Binary;
using System.IO.Compression;
using ForzaCryptoTool;
using Microsoft.Data.Sqlite;
using HorizonArchive;

if (args.Contains("--price-column-migration-test"))
{
    var config = new TableColumnConfig { Order = ["model", "make", "year", "action", "type", "class", "pi", "acquisition"], Hidden = ["type"] };
    if (!config.IsValid()) throw new Exception("Legacy configuration rejected.");
    config.MigrateLegacy();
    if (!config.IsValid() || string.Join(",", config.Order) != "model,make,year,action,type,class,pi,price,acquisition" || config.Hidden.Single() != "type")
        throw new Exception("Legacy column preferences not preserved.");
    var bad = new TableColumnConfig { Order = ["model", "model", "year", "action", "type", "class", "pi", "acquisition"] };
    bad.MigrateLegacy();
    if (bad.IsValid()) throw new Exception("Invalid legacy configuration accepted.");
    Console.WriteLine("Price column: legacy order and hidden columns preserved; invalid configuration rejected.");
    return 0;
}

if (args.Contains("--catalog-base-cost-test"))
{
    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    var cars = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")), options) ?? throw new Exception("Catalogue missing.");
    var prices = GarageReader.CatalogPricesByName(GarageDiscovery.FindGameRoot(), cars);
    if (prices.Count == 0 || prices.Values.Any(value => value <= 0)) throw new Exception("No usable catalog values.");
    Console.WriteLine($"Catalog values: {prices.Count} matched of {cars.Count}; all displayed values positive.");
    if (prices.TryGetValue("2025 GR GT (Prototype)", out long grValue)) Console.WriteLine($"GR GT (Prototype) base value: {grValue} CR");
    var names = GarageReader.CatalogNamesById(GarageDiscovery.FindGameRoot(), cars);
    foreach (var car in cars.Where(car => !prices.ContainsKey(car.Name))) Console.WriteLine($"Value unavailable: {car.Name}; mapped game IDs: {string.Join(", ", names.Where(pair => pair.Value == car.Name).Select(pair => pair.Key))}");
    return 0;
}

if (args.Contains("--theme-export-options-test"))
{
    var original = new UserThemeStore.Theme { Name = "test", BackgroundId = "background", Overrides = new() { ["base.bg"] = "#123456" }, Appearance = new ThemePackage.Appearance(CarPreviewMode: "custom", CarPreviewColor: "#123456", PartPreviewMode: "white", PartPreviewColor: "#ffffff", SolidColor: "#010203") };
    foreach (bool media in new[] { false, true }) foreach (bool previews in new[] { false, true })
    {
        var result = ThemePackageTransfer.SelectExportContent(original, media, previews);
        if ((result.BackgroundId is not null) != media || (result.Appearance!.SolidColor is not null) != media || (result.Appearance.CarPreviewMode is not null) != previews || (result.Appearance.PartPreviewMode is not null) != previews || result.Overrides["base.bg"] != "#123456") throw new Exception("Export option mismatch");
    }
    if (original.BackgroundId != "background" || original.Appearance!.SolidColor != "#010203" || original.Appearance.CarPreviewMode != "custom") throw new Exception("Source theme was changed");
    Console.WriteLine("Theme export selection preserves source: OK"); return 0;
}

if (args.Contains("--hold-settings-test"))
{
    int index = Array.IndexOf(args, "--hold-settings-test");
    if (index + 1 >= args.Length) throw new ArgumentException("Settings fixture required.");
    string file = Path.GetFullPath(args[index + 1]), parent = Path.GetDirectoryName(file)!;
    string tempBase = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    if (!parent.StartsWith(tempBase, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(parent).StartsWith("ha-section-reset-", StringComparison.Ordinal) || Path.GetFileName(file) != "settings.json") throw new InvalidOperationException("Unsafe settings lock target.");
    using var locked = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
    Console.WriteLine("LOCKED"); Console.Out.Flush(); Console.ReadLine(); return 0;
}

if (args.Contains("--appearance-reset-disk-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-appearance-reset-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", root);
    string file = Path.Combine(root, "settings.json"), theme = Path.Combine(root, "custom-themes.json"), assets = Path.Combine(root, "background-assets"), asset = Path.Combine(assets, "sentinel"); Directory.CreateDirectory(assets);
    try
    {
        File.WriteAllText(theme, "theme fixture"); File.WriteAllText(asset, "background fixture");
        var current = new HorizonArchive.AppSettings.Settings { Theme = "daylight", ZoomFactor = 1.5, BackgroundId = Guid.NewGuid().ToString() };
        HorizonArchive.AppSettings.Save(current); byte[] beforeAppearance = File.ReadAllBytes(file);
        using (var locked = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { HorizonArchive.AppSettings.Save(SettingsReset.CreateAppearance(current)); throw new Exception("Locked reset succeeded"); }
            catch (IOException) { }
        }
        if (!beforeAppearance.SequenceEqual(File.ReadAllBytes(file))) throw new Exception("Failed reset changed settings");
        HorizonArchive.AppSettings.Save(SettingsReset.CreateAppearance(current));
        var reset = HorizonArchive.AppSettings.Read();
        if (reset.Theme != "horizon" || reset.ZoomFactor != 1 || reset.BackgroundId is not null || File.ReadAllText(theme) != "theme fixture" || File.ReadAllText(asset) != "background fixture") throw new Exception("Appearance reset lost data");
        Console.WriteLine("Appearance reset: locked-file failure preserved settings, subsequent reset kept theme and background files."); return 0;
    }
    finally { if (File.Exists(asset)) File.Delete(asset); Directory.Delete(assets); foreach (string item in Directory.EnumerateFiles(root)) File.Delete(item); Directory.Delete(root); }
}

if (args.Contains("--radar-reset-disk-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-radar-reset-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", root);
    string file = Path.Combine(root, "settings.json");
    try
    {
        var current = new HorizonArchive.AppSettings.Settings { RadarFill = "never", RadarRememberReference = true, Theme = "daylight" };
        HorizonArchive.AppSettings.Save(current); byte[] beforeRadar = File.ReadAllBytes(file);
        using (var locked = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { HorizonArchive.AppSettings.Save(SettingsReset.CreateRadar(current)); throw new Exception("Locked reset succeeded"); }
            catch (IOException) { }
        }
        if (!beforeRadar.SequenceEqual(File.ReadAllBytes(file)) || Directory.EnumerateFiles(root, "*.tmp").Any()) throw new Exception("Failed radar reset changed settings or left temp file");
        HorizonArchive.AppSettings.Save(SettingsReset.CreateRadar(current));
        var restored = HorizonArchive.AppSettings.Read();
        if (restored.RadarFill != "auto" || restored.RadarRememberReference || restored.Theme != "daylight") throw new Exception("Radar reset did not preserve unrelated settings");
        Console.WriteLine("Radar reset: locked-file failure preserved settings, subsequent reset succeeded."); return 0;
    }
    finally { foreach (string item in Directory.EnumerateFiles(root)) File.Delete(item); Directory.Delete(root); }
}

if (args.Contains("--garage-copy-read-test"))
{
    var profilesForCopy = GarageDiscovery.FindProfiles();
    if (profilesForCopy.Count != 1) throw new InvalidOperationException("Copy test requires exactly one detected profile.");
    string originalProfile = profilesForCopy[0].Path, gameRootForCopy = GarageDiscovery.FindGameRoot();
    string gameFile = Path.Combine(gameRootForCopy, "media", "Stripped", "gamedbRC.slt");
    byte[] originalBytes = File.ReadAllBytes(originalProfile), originalHash = SHA256.HashData(originalBytes), gameHash = SHA256.HashData(File.ReadAllBytes(gameFile));
    string work = Path.Combine(Path.GetTempPath(), "ha-garage-read-copy-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(work);
    string copy = Path.Combine(work, "C_ProfileData");
    try
    {
        File.WriteAllBytes(copy, originalBytes);
        var catalogForCopy = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new Exception("Missing catalogue fixture");
        var entriesForCopy = GarageReader.Read(copy, gameRootForCopy, catalogForCopy);
        if (!originalHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(copy))) || !originalHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(originalProfile))) || !gameHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(gameFile)))) throw new IOException("Source file changed during copy test.");
        if (entriesForCopy.Select(x => x.InstanceId).Distinct().Count() != entriesForCopy.Count) throw new InvalidDataException("Duplicate garage instance IDs.");
        Console.WriteLine($"Garage copy read: {entriesForCopy.Count} instances, {entriesForCopy.Select(x => x.CarId).Distinct().Count()} distinct car IDs, {entriesForCopy.Count(x => x.CatalogName is not null)} matched; copy, original profile and GameDB hashes unchanged.");
        return 0;
    }
    finally { if (File.Exists(copy)) File.Delete(copy); Directory.Delete(work); }
}

if (args.Contains("--catalog-live-read-test"))
{
    var downloadedCatalog = await CatalogStore.Download();
    var bundledCatalog = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new Exception("Missing bundled catalogue fixture");
    var bundledNames = bundledCatalog.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
    var downloadedNames = downloadedCatalog.Cars.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
    Console.WriteLine($"Official catalogue parsed: {downloadedCatalog.Cars.Count} models; bundled: {bundledCatalog.Count}; additions: {downloadedNames.Except(bundledNames).Count()}; removals: {bundledNames.Except(downloadedNames).Count()}. No files saved.");
    return 0;
}

if (args.Contains("--catalog-network-failure-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-catalog-network-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root); Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", root);
    try
    {
        var cars = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new Exception("Missing catalogue fixture");
        CatalogStore.Save(new CatalogStore.Snapshot(1, DateTimeOffset.UtcNow, cars));
        string target = Path.Combine(root, "catalog.json"), originalCatalog = File.ReadAllText(target);
        async Task Reject(Func<HttpResponseMessage> response)
        {
            using var client = new System.Net.Http.HttpClient(new FixtureHttpHandler(response));
            bool rejected = false;
            try { var snapshot = await CatalogStore.DownloadFrom(client); CatalogStore.Save(snapshot); }
            catch (Exception ex) when (ex is HttpRequestException or InvalidDataException) { rejected = true; }
            if (!rejected || File.ReadAllText(target) != originalCatalog || CatalogStore.Load()?.Cars.Count != cars.Count) throw new Exception("Failed download altered stored catalogue");
        }
        await Reject(() => throw new HttpRequestException("synthetic offline failure"));
        await Reject(() => new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
        await Reject(() => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("<html><table><tr><th>Changed site</th></tr></table></html>") });
        await Reject(() => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("<table><tr><th>Make</th><th>Car Name</th><th>Car Type</th><th>Car Class</th><th>Country</th><th>Collection</th><th>Add-Ons</th></tr><tr><td>Incomplete</td></tr></table>") });
        Console.WriteLine("Catalog network failures: offline, HTTP error, changed page and malformed row preserve the prior catalogue."); return 0;
    }
    finally { foreach (string file in Directory.EnumerateFiles(root)) File.Delete(file); Directory.Delete(root); }
}

if (args.Contains("--prepare-all-game-locales"))
{
    int index = Array.IndexOf(args, "--prepare-all-game-locales");
    if (index + 1 >= args.Length || !Path.IsPathFullyQualified(args[index + 1])) throw new ArgumentException("Supply an absolute output directory.");
    string rootForAll = GarageDiscovery.FindGameRoot();
    var stateForAll = StateStore.Load();
    var catalogForAll = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
    var known = stateForAll is null ? new List<GarageMetadata.Upgrade>() : GarageReader.EnrichUpgradeLocalization(stateForAll.Garage, rootForAll, catalogForAll).SelectMany(car => car.Upgrades).ToList();
    string dbPath = Path.Combine(rootForAll, "media", "Stripped", "gamedbRC.slt");
    using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
    {
        db.Open();
        foreach (var (table, field) in new[] { ("Upgrades", "name"), ("UpgradeAreas", "category") })
        {
            using var command = db.CreateCommand(); command.CommandText = $"SELECT DISTINCT Name FROM {table} WHERE Name LIKE '_&%'";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                string reference = reader.GetString(0);
                known.Add(new GarageMetadata.Upgrade("", 0, null, "", "", null, NameKey: field == "name" ? reference : null, CategoryKey: field == "category" ? reference : null));
            }
        }
    }
    var output = GameLocalization.ExportAll(rootForAll, args[index + 1], known);
    Console.WriteLine($"Prepared {output.Languages} complete game-key files containing {output.Strings} entries: {output.Directory}");
    return 0;
}

if (args.Contains("--prepare-game-locales"))
{
    int index = Array.IndexOf(args, "--prepare-game-locales");
    if (index + 1 >= args.Length || !Path.IsPathFullyQualified(args[index + 1])) throw new ArgumentException("Supply an absolute output directory.");
    var state = StateStore.Load() ?? throw new InvalidDataException("Garage state is unavailable.");
    string localeGameRoot = GarageDiscovery.FindGameRoot();
    var localeCatalog = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
    var enriched = GarageReader.EnrichUpgradeLocalization(state.Garage, localeGameRoot, localeCatalog);
    var parts = enriched.SelectMany(car => car.Upgrades).ToArray();
    var output = GameLocalization.Export(localeGameRoot, args[index + 1], parts);
    Console.WriteLine($"Prepared {output.Languages} language files with {output.Strings} game strings from {parts.Length} garage upgrades: {output.Directory}");
    return 0;
}

if (args.Contains("--game-locales-read-test"))
{
    string root = GarageDiscovery.FindGameRoot();
    string dir = Path.Combine(root, "media", "Stripped", "StringTables");
    using var english = ZipFile.OpenRead(Path.Combine(dir, "EN.zip"));
    var enNames = GarageMetadata.ReadStrings(english, "Upgrades.str");
    var enCategories = GarageMetadata.ReadStrings(english, "UpgradeAreas.str");
    uint nameKey = enNames.First(pair => !string.IsNullOrWhiteSpace(pair.Value)).Key;
    uint categoryKey = enCategories.First(pair => !string.IsNullOrWhiteSpace(pair.Value)).Key;
    string nameRef = "_&" + unchecked((int)nameKey).ToString(System.Globalization.CultureInfo.InvariantCulture);
    string categoryRef = "_&" + categoryKey.ToString(System.Globalization.CultureInfo.InvariantCulture);
    var part = new GarageMetadata.Upgrade("test", 1, null, "", "", null, NameKey: nameRef, CategoryKey: categoryRef);
    foreach (string language in new[] { "en", "ru", "de", "pt-BR", "es-MX", "zh-CN", "ja" })
    {
        string path = Path.Combine(dir, GameLocalization.Supported[language] + ".zip");
        byte[] beforeHash = SHA256.HashData(File.ReadAllBytes(path));
        using var archive = ZipFile.OpenRead(path);
        var names = GarageMetadata.ReadStrings(archive, "Upgrades.str");
        var areas = GarageMetadata.ReadStrings(archive, "UpgradeAreas.str");
        var result = GameLocalization.Read(root, language, [part]);
        if (names.TryGetValue(nameKey, out var expectedName) && !string.IsNullOrWhiteSpace(expectedName) && result.GetValueOrDefault("upgrade.name." + nameRef[2..]) != expectedName) throw new Exception("Game name mismatch: " + language);
        if (areas.TryGetValue(categoryKey, out var expectedCategory) && !string.IsNullOrWhiteSpace(expectedCategory) && result.GetValueOrDefault("upgrade.category." + categoryRef[2..]) != expectedCategory) throw new Exception("Game category mismatch: " + language);
        if (!beforeHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(path)))) throw new Exception("Game archive changed");
    }
    if (GameLocalization.Read(root, "unknown", [part]).Count != 0) throw new Exception("Unknown language should be empty");
    string exportRoot = Path.Combine(Path.GetTempPath(), "ha-game-languages-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(exportRoot);
    try
    {
        var export = GameLocalization.Export(root, exportRoot, [part]);
        if (export.Languages == 0 || !Directory.EnumerateFiles(export.Directory, "*.json").Any()) throw new Exception("No game language files generated");
        foreach (string file in Directory.EnumerateFiles(export.Directory, "*.json"))
            if (!LocalizationCatalog.IsUsableUserCatalog(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file))) throw new Exception("Generated language file invalid");
        Console.WriteLine($"Generated valid partial translations: {export.Languages} languages, {export.Strings} entries");
    }
    finally { Directory.Delete(exportRoot, true); }
    Console.WriteLine("Game strings: seven languages, regional variants, signed key and unchanged archives: OK"); return 0;
}

if (args.Contains("--game-locales-audit"))
{
    string root = GarageDiscovery.FindGameRoot();
    string directory = Path.Combine(root, "media", "Stripped", "StringTables");
    foreach (string file in Directory.EnumerateFiles(directory, "*.zip").OrderBy(Path.GetFileName))
    {
        using var archive = ZipFile.OpenRead(file);
        string[] wanted = ["Upgrades.str", "UpgradeAreas.str", "Data_Car.str", "List_CarMake.str"];
        Console.WriteLine(Path.GetFileName(file) + ": " + string.Join(", ", wanted.Where(name => archive.GetEntry(name) is not null)));
    }
    return 0;
}

if (args.Contains("--settings-reset-model-test"))
{
    var resetOriginal = new HorizonArchive.AppSettings.Settings { GameDirectory = @"C:\Games\Forza", ProfilePath = @"C:\Games\profile", StartupTab = "garage", LastTab = "stats", LastCatalogView = "cards", LastGarageView = "table", CardColumns = "8", RememberFilters = true, WatchGarageChanges = true, AutoBackupEnabled = true, Theme = "daylight", BackgroundId = Guid.NewGuid().ToString(), WindowPlacement = new() { Left = 1, Top = 2, Right = 901, Bottom = 702 } };
    string serialized = JsonSerializer.Serialize(resetOriginal);
    var reset = SettingsReset.CreateAll(resetOriginal);
    var expected = new HorizonArchive.AppSettings.Settings { GameDirectory = resetOriginal.GameDirectory, WindowPlacement = resetOriginal.WindowPlacement, LastTab = resetOriginal.LastTab, LastCatalogView = resetOriginal.LastCatalogView, LastGarageView = resetOriginal.LastGarageView, CardColumns = "4" };
    if (JsonSerializer.Serialize(reset) != JsonSerializer.Serialize(expected)) throw new Exception("Reset model did not match defaults and preserved fields");
    if (JsonSerializer.Serialize(resetOriginal) != serialized) throw new Exception("Reset model changed original settings");
    var catalogReset = SettingsReset.CreateCatalog(resetOriginal);
    UiPreferenceBackup.Validate("{\"version\":1,\"scroll\":{\"catalog\":0,\"catalogTable\":500,\"catalogTableX\":40,\"garageTable\":200,\"garageTableX\":10}}");
    var appearanceReset = SettingsReset.CreateAppearance(resetOriginal);
    if (appearanceReset.Theme != "horizon" || appearanceReset.BackgroundId is not null || appearanceReset.ZoomFactor != 1 || appearanceReset.ThemeBackgroundMode != "theme" || appearanceReset.GameDirectory != resetOriginal.GameDirectory || appearanceReset.ProfilePath != resetOriginal.ProfilePath || appearanceReset.WatchGarageChanges != resetOriginal.WatchGarageChanges || resetOriginal.Theme != "daylight" || resetOriginal.BackgroundId is null) throw new Exception("Appearance reset changed unrelated settings or original");
    resetOriginal.RadarShowScale = false; resetOriginal.RadarRememberReference = true; resetOriginal.RadarFill = "never"; resetOriginal.RadarFillOpacity = .25; resetOriginal.RadarLineWidth = 4;
    var radarReset = SettingsReset.CreateRadar(resetOriginal);
    if (!radarReset.RadarShowScale || !radarReset.RadarHighlightBest || !radarReset.RadarShowStock || radarReset.RadarRememberReference || radarReset.RadarFill != "auto" || radarReset.RadarFillOpacity != .1 || radarReset.RadarLineWidth != 2 || radarReset.Theme != resetOriginal.Theme || radarReset.ProfilePath != resetOriginal.ProfilePath || resetOriginal.RadarFill != "never") throw new Exception("Radar reset changed unrelated data or missed defaults");
    resetOriginal.RadarShowScale = true; resetOriginal.RadarRememberReference = false; resetOriginal.RadarFill = "auto"; resetOriginal.RadarFillOpacity = .1; resetOriginal.RadarLineWidth = 2;
    if (catalogReset.Theme != resetOriginal.Theme || catalogReset.GameDirectory != resetOriginal.GameDirectory || catalogReset.ProfilePath != resetOriginal.ProfilePath || catalogReset.WatchGarageChanges != resetOriginal.WatchGarageChanges || catalogReset.CardColumns != "4" || catalogReset.RememberFilters || catalogReset.GroupGarageModels || JsonSerializer.Serialize(resetOriginal) != serialized) throw new Exception("Catalog reset modified unrelated settings or missed defaults");
    HorizonArchive.AppSettings.Validate(reset, _ => true);
    const string executable = @"C:\Apps\HorizonArchive.exe";
    var startup = new FakeStartupStore { Value = "\"" + executable + "\"" };
    bool trayMinimized = true; string trayAction = "tray"; HorizonArchive.AppSettings.Settings? written = null;
    resetOriginal.MinimizeToTray = true; resetOriginal.CloseAction = "tray";
    void Configure(bool minimized, string action) { trayMinimized = minimized; trayAction = action; }
    var generalReset = SettingsReset.CreateGeneral(resetOriginal);
    if (generalReset.StartupTab != "catalog" || generalReset.Language != "ru" || !generalReset.RememberWindow || !generalReset.ShowZoomNotice || generalReset.CloseAction != "exit" || generalReset.MinimizeToTray || generalReset.Theme != resetOriginal.Theme || generalReset.WatchGarageChanges != resetOriginal.WatchGarageChanges || generalReset.ProfilePath != resetOriginal.ProfilePath) throw new Exception("General reset lost unrelated fields or missed defaults");
    try { SettingsReset.Commit(resetOriginal, startup, executable, Configure, _ => throw new IOException("simulated general save failure"), generalOnly: true); throw new Exception("General save failure accepted"); } catch (IOException) { }
    if (startup.Value as string != "\"" + executable + "\"" || !trayMinimized || trayAction != "tray") throw new Exception("General reset failed to restore native state");
    var committedGeneral = SettingsReset.Commit(resetOriginal, startup, executable, Configure, value => written = value, generalOnly: true);
    if (!ReferenceEquals(written, committedGeneral) || committedGeneral.Theme != resetOriginal.Theme || startup.Value is not null || trayMinimized || trayAction != "exit") throw new Exception("General reset commit failed");
    startup.Value = "\"" + executable + "\""; Configure(true, "tray");
    try { SettingsReset.Commit(resetOriginal, startup, executable, Configure, _ => throw new IOException("simulated save failure")); throw new Exception("Save failure accepted"); }
    catch (IOException) { }
    if (startup.Value as string != "\"" + executable + "\"" || !trayMinimized || trayAction != "tray") throw new Exception("Native reset rollback failed");
    bool firstTrayCall = true;
    void FailTrayOnce(bool minimized, string action) { Configure(minimized, action); if (firstTrayCall) { firstTrayCall = false; throw new IOException("simulated tray failure"); } }
    try { SettingsReset.Commit(resetOriginal, startup, executable, FailTrayOnce, _ => throw new Exception("Unexpected save")); throw new Exception("Tray failure accepted"); }
    catch (IOException) { }
    if (startup.Value as string != "\"" + executable + "\"" || !trayMinimized || trayAction != "tray") throw new Exception("Tray failure did not restore native state");
    startup.FailWrites = true;
    try { SettingsReset.Commit(resetOriginal, startup, executable, Configure, _ => throw new Exception("Unexpected save")); throw new Exception("Startup failure accepted"); }
    catch (IOException) { }
    startup.FailWrites = false;
    if (startup.Value as string != "\"" + executable + "\"" || !trayMinimized || trayAction != "tray") throw new Exception("Startup failure changed state");
    try
    {
        SettingsReset.Commit(resetOriginal, startup, executable, Configure, _ => { startup.FailWrites = true; throw new IOException("simulated save failure"); });
        throw new Exception("Rollback failure accepted");
    }
    catch (AggregateException ex) when (ex.InnerExceptions.Count == 2 && ex.InnerExceptions.All(error => error is IOException)) { }
    finally { startup.FailWrites = false; startup.Value = "\"" + executable + "\""; }
    if (!trayMinimized || trayAction != "tray") throw new Exception("Tray rollback was skipped after registration rollback failed");
    var committed = SettingsReset.Commit(resetOriginal, startup, executable, Configure, value => written = value);
    if (startup.Value is not null || trayMinimized || trayAction != "exit" || !ReferenceEquals(written, committed) || committed.GameDirectory != resetOriginal.GameDirectory) throw new Exception("Full reset commit failed");
    startup.Value = "unrelated command";
    SettingsReset.Commit(resetOriginal, startup, executable, Configure, _ => { });
    if (!Equals(startup.Value, "unrelated command")) throw new Exception("Unrelated startup entry changed");
    Console.WriteLine("Full reset model: defaults, preserved local fields, validation and original settings unchanged: OK"); return 0;
}

if (args.Contains("--background-large-count-test"))
{
    string? oldDir = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
    string dir = Path.Combine(Path.GetTempPath(), "ha-bg-limits-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", dir);
    try
    {
        byte[] image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/aWQAAAAASUVORK5CYII=");
        for (int i = 0; i < 201; i++) BackgroundLibrary.ImportBytes($"small{i}.png", image);
        string large = Path.Combine(dir, "large.png");
        using (var stream = File.Create(large)) { stream.Write(image); stream.SetLength(65L * 1024 * 1024); }
        var item = BackgroundLibrary.Import(large);
        if (BackgroundLibrary.Read().Items.Count != 202 || new FileInfo(BackgroundLibrary.AssetPath(item)).Length != 65L * 1024 * 1024) throw new Exception("Large import or count failed");
        var inputs = new List<ApplicationBackup.Input>();
        foreach (string name in new[] { "garage.json", "settings.json", "themes.json", "backgrounds.json" }) inputs.Add(new(name, () => new MemoryStream(new byte[] { 123, 125 })));
        foreach (var background in BackgroundLibrary.Read().Items) { var captured = background; inputs.Add(new("media/" + Guid.Parse(captured.Id).ToString("N") + captured.Extension, () => File.OpenRead(BackgroundLibrary.AssetPath(captured)))); }
        using var archive = new MemoryStream(); var manifest = ApplicationBackup.Write(archive, inputs); archive.Position = 0; var verified = ApplicationBackup.Verify(archive);
        if (manifest.Entries.Count != 206 || verified.Entries.Count != 206 || !verified.Entries.Any(e => e.Length == 65L * 1024 * 1024)) throw new Exception("Large backup verification failed");
        Console.WriteLine("202 backgrounds and 65 MiB streamed import/backup verified."); return 0;
    }
    finally { Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", oldDir); Directory.Delete(dir, true); }
}

if (args.Contains("--background-full-restore-test"))
{
    string? oldDir = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
    string dir = Path.Combine(Path.GetTempPath(), "ha-bg-restore-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", dir);
    try
    {
        byte[] image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/aWQAAAAASUVORK5CYII=");
        for (int i = 0; i < 201; i++) BackgroundLibrary.ImportBytes($"small{i}.png", image);
        string source = Path.Combine(dir, "large.png"); using (var stream = File.Create(source)) { stream.Write(image); stream.SetLength(65L * 1024 * 1024); }
        var item = BackgroundLibrary.Import(source); string asset = BackgroundLibrary.AssetPath(item);
        byte[] savedHash; using (var stream = File.OpenRead(asset)) savedHash = SHA256.HashData(stream);
        var settings = new HorizonArchive.AppSettings.Settings(); var state = new StateStore.State(2, DateTimeOffset.UtcNow, new(), new(), new());
        string archive = Path.Combine(dir, "backup.habackup"); ApplicationBackupOperations.Export(archive, state, settings, "{\"version\":1}");
        using (var stream = new FileStream(asset, FileMode.Open, FileAccess.Write)) { stream.Position = stream.Length - 1; stream.WriteByte(123); }
        byte[] changedHash; using (var stream = File.OpenRead(asset)) changedHash = SHA256.HashData(stream);
        string stage = Path.Combine(dir, "stage"), recovery = Path.Combine(dir, "recovery"), recovery2 = Path.Combine(dir, "recovery2");
        foreach (var path in new[] { stage, recovery, recovery2 }) Directory.CreateDirectory(path);
        ApplicationBackupPreparation.Prepared prepared; using (var stream = File.OpenRead(archive)) prepared = ApplicationBackupOperations.PrepareRestore(stream, settings, stage);
        string relative = "background-assets/" + Guid.Parse(item.Id).ToString("N") + item.Extension;
        int targetIndex = prepared.Files.ToList().FindIndex(file => file.RelativeTarget == relative); if (targetIndex < 0) throw new Exception("Missing large file");
        try { BackupRestoreTransaction.Apply(prepared, stage, dir, recovery, index => { if (index == targetIndex) throw new IOException("Simulated interruption"); }); throw new Exception("No interruption"); } catch (IOException) { }
        using (var stream = File.OpenRead(asset)) if (!SHA256.HashData(stream).SequenceEqual(changedHash)) throw new Exception("Rollback lost original large file");
        BackupRestoreTransaction.Apply(prepared, stage, dir, recovery2);
        using (var stream = File.OpenRead(asset)) if (!SHA256.HashData(stream).SequenceEqual(savedHash)) throw new Exception("Restored large file differs");
        if (BackgroundLibrary.Read().Items.Count != 202 || BackgroundLibrary.Measure().Missing != 0) throw new Exception("Restored background library invalid");
        Console.WriteLine("202 backgrounds: full restore and 65 MiB rollback verified by hash."); return 0;
    }
    finally { Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", oldDir); Directory.Delete(dir, true); }
}

if (args.Contains("--large-gif-still-test"))
{
    string dir = Path.Combine(Path.GetTempPath(), "ha-large-gif-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
    try
    {
        string path = Path.Combine(dir, "still.gif"); byte[] gif = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
        using (var stream = File.Create(path)) { stream.Write(gif); stream.SetLength(65L * 1024 * 1024); }
        if (BackgroundStillFrame.IsAnimated(path) != false || BackgroundStillFrame.Decode(path).Length == 0) throw new Exception("Large GIF still frame failed");
        Console.WriteLine("65 MiB GIF animation detection and still frame: OK"); return 0;
    }
    finally { Directory.Delete(dir, true); }
}

if (args.Contains("--theme-stream-test"))
{
    string? oldDir = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
    string dir = Path.Combine(Path.GetTempPath(), "ha-theme-stream-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", dir);
    try
    {
        int sizeMiB = int.TryParse(Environment.GetEnvironmentVariable("HA_TEST_MEDIA_MIB"), out var requestedSize) && requestedSize is >= 1 and <= 1024 ? requestedSize : 129;
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/aWQAAAAASUVORK5CYII=");
        string media = Path.Combine(dir, "background.png"), output = Path.Combine(dir, "theme.hatheme");
        using (var file = File.Create(media)) { file.Write(png); file.SetLength((long)sizeMiB * 1024 * 1024); }
        var package = new ThemePackage.Package(new("HorizonArchiveTheme", 1, "Test", "horizon"), new(), new(), png);
        using (var file = File.Create(output)) using (var input = File.OpenRead(media)) ThemePackageStreaming.Export(file, package, "media/background.png", input);
        using var archived = ZipFile.OpenRead(output); var contents = ThemePackageStreaming.Inspect(archived);
        if (contents.Package.Metadata.Name != "Test" || contents.MediaName != "media/background.png" || archived.GetEntry(contents.MediaName)!.Length != (long)sizeMiB * 1024 * 1024) throw new Exception("Stream package mismatch");
        var installed = ThemePackageTransfer.InstallStream(contents, archived); var item = BackgroundLibrary.Find(installed.Themes.Single().BackgroundId)!;
        using (var original = File.OpenRead(media)) using (var copy = File.OpenRead(BackgroundLibrary.AssetPath(item))) if (!SHA256.HashData(original).SequenceEqual(SHA256.HashData(copy))) throw new Exception("Media mismatch");
        string indexBefore = File.ReadAllText(Path.Combine(dir, "backgrounds.json")); string themesBefore = File.ReadAllText(Path.Combine(dir, "custom-themes.json"));
        var filesBefore = Directory.GetFiles(Path.Combine(dir, "background-assets")).Select(Path.GetFileName).Order().ToArray();
        bool failed = false; try { ThemePackageTransfer.InstallStream(contents, archived, _ => throw new IOException("Simulated theme save failure")); } catch (IOException) { failed = true; }
        if (!failed || File.ReadAllText(Path.Combine(dir, "backgrounds.json")) != indexBefore || File.ReadAllText(Path.Combine(dir, "custom-themes.json")) != themesBefore || !Directory.GetFiles(Path.Combine(dir, "background-assets")).Select(Path.GetFileName).Order().SequenceEqual(filesBefore)) throw new Exception("Failed stream install did not roll back");
        foreach (string forbidden in new[] { "../escape", "media/unknown.exe", "manifest.json" })
        {
            using var invalid = new MemoryStream();
            using (var zip = new ZipArchive(invalid, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var existing in archived.Entries.Where(e => e.FullName != contents.MediaName)) { using var from = existing.Open(); using var to = zip.CreateEntry(existing.FullName).Open(); from.CopyTo(to); }
                using var bad = zip.CreateEntry(forbidden).Open(); bad.WriteByte(0);
            }
            invalid.Position = 0; using var badArchive = new ZipArchive(invalid, ZipArchiveMode.Read);
            bool rejected = false; try { ThemePackageStreaming.Inspect(badArchive); } catch (InvalidDataException) { rejected = true; }
            if (!rejected) throw new Exception("Invalid streaming package accepted: " + forbidden);
        }
        Console.WriteLine($"Stream theme package with {sizeMiB} MiB media, installation, rollback and invalid entries: OK"); return 0;
    }
    finally { Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", oldDir); Directory.Delete(dir, true); }
}

if (args.Contains("--diagnostic-log-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-diagnostic-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    string blocked = Path.Combine(root, "file-not-directory");
    try
    {
        File.WriteAllText(blocked, "keep");
        DiagnosticLog.Write(blocked, "settings", new IOException("sensitive message"));
        DiagnosticLog.Write(root, "backup-export", new IOException(@"C:\Private\secret-token"));
        DiagnosticLog.Write(root, "private-operation", new ArgumentException("sensitive text"));
        DiagnosticLog.Write(root, "startup", new System.Runtime.InteropServices.COMException(@"C:\Private\secret-token", unchecked((int)0x80080005)), "initialize-webview");
        DiagnosticLog.Write(root, "startup", new Exception("sensitive text"), "sensitive-stage");
        string folder = Path.Combine(root, "logs"); string[] files = Directory.GetFiles(folder, "events-*.jsonl");
        if (files.Length != 1) throw new Exception("Expected one event file");
        string[] lines = File.ReadAllLines(files[0]);
        if (lines.Length != 4 || lines.Any(line => line.Contains("Private") || line.Contains("secret") || line.Contains("sensitive"))) throw new Exception("Sensitive diagnostic data leaked");
        using var first = JsonDocument.Parse(lines[0]); using var second = JsonDocument.Parse(lines[1]);
        using var third = JsonDocument.Parse(lines[2]); using var fourth = JsonDocument.Parse(lines[3]);
        if (first.RootElement.GetProperty("operation").GetString() != "backup-export" || first.RootElement.GetProperty("errorType").GetString() != "IOException" || second.RootElement.GetProperty("operation").GetString() != "other" || File.ReadAllText(blocked) != "keep") throw new Exception("Diagnostic events invalid");
        if (third.RootElement.GetProperty("stage").GetString() != "initialize-webview" || third.RootElement.GetProperty("hresult").GetString() != "0x80080005" || fourth.RootElement.GetProperty("stage").ValueKind != JsonValueKind.Null) throw new Exception("Diagnostic context invalid");
        Console.WriteLine("Diagnostic log: HRESULT, allowlisted stage, privacy and unwritable directory passed."); return 0;
    }
    finally
    {
        string folder = Path.Combine(root, "logs"); if (Directory.Exists(folder)) { foreach (string file in Directory.EnumerateFiles(folder)) File.Delete(file); Directory.Delete(folder); }
        if (File.Exists(blocked)) File.Delete(blocked); Directory.Delete(root);
    }
}

if (args.Contains("--web-cache-measurement-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-webcache-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    string view = Path.Combine(root, "EBWebView"), cacheProfile = Path.Combine(view, "Default"), cache = Path.Combine(cacheProfile, "Cache"), nested = Path.Combine(cache, "Cache_Data"), storage = Path.Combine(cacheProfile, "Local Storage"), link = Path.Combine(cache, "external-link"), external = Path.Combine(root, "external");
    bool linked = false;
    try
    {
        if (WebCacheMeasurement.Measure(root) is not { Bytes: 0, Partial: false }) throw new Exception("Missing cache incorrect");
        Directory.CreateDirectory(view); Directory.CreateDirectory(cacheProfile);
        File.WriteAllText(cache, "not a directory");
        if (WebCacheMeasurement.Measure(root) is not { Bytes: 0, Partial: true }) throw new Exception("Invalid cache path reported as complete");
        File.Delete(cache);
        foreach (string directory in new[] { view, cacheProfile, cache, nested, storage, external }) Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(cache, "one"), new byte[11]); File.WriteAllBytes(Path.Combine(nested, "two"), new byte[17]);
        File.WriteAllBytes(Path.Combine(storage, "user"), new byte[200]); File.WriteAllBytes(Path.Combine(external, "outside"), new byte[300]);
        if (WebCacheMeasurement.Measure(root) is not { Bytes: 28, Partial: false }) throw new Exception("Cache size included user storage");
        try { Directory.CreateSymbolicLink(link, external); linked = true; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException) { }
        if (linked && WebCacheMeasurement.Measure(root) is not { Bytes: 28, Partial: true }) throw new Exception("Cache followed a link");
        Console.WriteLine("WebView cache estimate: missing, nested files, storage exclusion and links=" + (linked ? "passed" : "not available")); return 0;
    }
    finally
    {
        if (linked) Directory.Delete(link);
        foreach (var pair in new[] { (cache,"one"), (nested,"two"), (storage,"user"), (external,"outside") }) { string file = Path.Combine(pair.Item1,pair.Item2); if (File.Exists(file)) File.Delete(file); }
        foreach (string dir in new[] { nested, cache, storage, cacheProfile, view, external, root }) if (Directory.Exists(dir)) Directory.Delete(dir);
    }
}

if (args.Contains("--catalog-update-schedule-test"))
{
    var now = DateTimeOffset.Parse("2026-12-14T12:00:00Z");
    if (CatalogUpdateSchedule.IsDue("off", null, now) || !CatalogUpdateSchedule.IsDue("startup", now, now) || !CatalogUpdateSchedule.IsDue("daily", null, now) || CatalogUpdateSchedule.IsDue("daily", now.AddHours(-23), now) || !CatalogUpdateSchedule.IsDue("daily", now.AddDays(-1), now) || CatalogUpdateSchedule.IsDue("weekly", now.AddDays(-6), now) || !CatalogUpdateSchedule.IsDue("weekly", now.AddDays(-7), now) || CatalogUpdateSchedule.IsDue("daily", now.AddMinutes(1), now)) throw new Exception("Catalog schedule failed");
    try { CatalogUpdateSchedule.IsDue("bad", null, now); throw new Exception("Unknown schedule accepted"); } catch (ArgumentException) { }
    Console.WriteLine("Catalog schedule: off, startup, missing, day/week boundaries and future timestamp passed."); return 0;
}

if (args.Contains("--backup-consistency-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-backup-consistency-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", root);
    string locales = Path.Combine(root, "locales"), file = Path.Combine(locales, "de.json"), added = Path.Combine(locales, "fr.json"), target = Path.Combine(root, "backup.habackup"); Directory.CreateDirectory(locales);
    try
    {
        var state = new StateStore.State(2, DateTimeOffset.UtcNow, new(), new(), new());
        var settings = new HorizonArchive.AppSettings.Settings();
        File.WriteAllText(file, "{\"settings.title\":\"Hallo\"}"); File.WriteAllText(target, "previous");
        void Reject(Action change, Func<HorizonArchive.AppSettings.Settings>? live = null)
        {
            try { ApplicationBackupOperations.Export(target, state, settings, "{\"version\":1}", liveSettings: live, afterArchiveWritten: change); throw new Exception("Changed snapshot was accepted"); } catch (IOException) { }
            if (File.ReadAllText(target) != "previous") throw new Exception("Changed snapshot replaced prior backup");
        }
        Reject(() => File.WriteAllText(file, "{\"settings.title\":\"Hella\"}"));
        Reject(() => File.WriteAllText(added, "{}")); File.Delete(added);
        var liveSettings = new HorizonArchive.AppSettings.Settings();
        Reject(() => liveSettings.ZoomFactor = 2, () => liveSettings);
        try { ApplicationBackupOperations.Export(target, state, settings, "{\"version\":1}", uiUnchanged: () => false); throw new Exception("Changed UI snapshot was accepted"); } catch (IOException) { }
        if (File.ReadAllText(target) != "previous") throw new Exception("Changed UI snapshot replaced previous backup");
        ApplicationBackupOperations.Export(target, state, settings, "{\"version\":1}");
        using var valid = File.OpenRead(target); _ = ApplicationBackupInspection.Inspect(valid, settings);
        Console.WriteLine("Backup consistency: same-size source changes, added files and settings changes rejected; previous backup preserved."); return 0;
    }
    finally
    {
        foreach (string item in Directory.EnumerateFiles(locales)) File.Delete(item); Directory.Delete(locales);
        foreach (string item in Directory.EnumerateFiles(root)) File.Delete(item); Directory.Delete(root);
    }
}

if (args.Contains("--backup-deletion-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-backup-deletion-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", root);
    string stage = Path.Combine(root, "stage"), recovery = Path.Combine(root, RestoreStartupRecovery.DirectoryName), locales = Path.Combine(root, "locales");
    foreach (string directory in new[] { stage, recovery }) Directory.CreateDirectory(directory);
    try
    {
        var settings = new HorizonArchive.AppSettings.Settings();
        var state = new StateStore.State(2, DateTimeOffset.UtcNow, new(), new(), new());
        using var archive = new MemoryStream(); ApplicationBackup.Write(archive, ApplicationBackupSource.Collect(state, settings, "{\"version\":1}")); archive.Position = 0;
        var prepared = ApplicationBackupPreparation.Prepare(archive, settings, stage);
        File.WriteAllText(Path.Combine(root, "catalog.json"), "previous-catalog"); Directory.CreateDirectory(locales);
        File.WriteAllText(Path.Combine(locales, "de.json"), "previous-locale"); File.WriteAllText(Path.Combine(locales, "notes.txt"), "keep");
        try { BackupRestoreTransaction.Apply(prepared with { Deletions = new[] { "catalog.json", "locales/de.json" } }, stage, root, recovery, i => { if (i == prepared.Files.Count) throw new IOException("failure after deletion"); }); throw new Exception("Failure was ignored"); } catch (IOException) { }
        if (File.ReadAllText(Path.Combine(root, "catalog.json")) != "previous-catalog" || File.ReadAllText(Path.Combine(locales, "de.json")) != "previous-locale") throw new Exception("Deletion rollback failed");
        RestoreStartupRecovery.PrepareSlot(root);
        ApplicationBackupOperations.CommitRestore(prepared, stage, root, recovery);
        if (File.Exists(Path.Combine(root, "catalog.json")) || File.Exists(Path.Combine(locales, "de.json")) || File.ReadAllText(Path.Combine(locales, "notes.txt")) != "keep") throw new Exception("Snapshot deletion mismatch");
        Console.WriteLine("Backup deletion: rollback, missing catalogue/locale restoration and unrelated-file preservation passed."); return 0;
    }
    finally
    {
        foreach (string directory in Directory.GetDirectories(root, "restore-history-*", SearchOption.TopDirectoryOnly).Concat(new[] { stage, recovery, locales })) if (Directory.Exists(directory)) { foreach (string file in Directory.EnumerateFiles(directory)) File.Delete(file); Directory.Delete(directory); }
        foreach (string file in Directory.EnumerateFiles(root)) File.Delete(file); Directory.Delete(root);
    }
}

if (args.Contains("--automatic-backup-store-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-auto-backup-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", root);
    string managed = Path.Combine(root, "HorizonArchive Backups");
    try
    {
        var state = new StateStore.State(2, DateTimeOffset.UtcNow, new() { "fixture" }, new(), new());
        var settings = new HorizonArchive.AppSettings.Settings();
        var first = AutomaticBackupStore.Create(root, 2, state, settings, "{\"version\":1}");
        var second = AutomaticBackupStore.Create(root, 2, state, settings, "{\"version\":1}");
        File.WriteAllText(first.Path, "changed by user");
        string unrelated = Path.Combine(managed, "user-file.habackup"); File.WriteAllText(unrelated, "keep");
        var third = AutomaticBackupStore.Create(root, 2, state, settings, "{\"version\":1}");
        if (third.PreservedModified != 1 || File.ReadAllText(first.Path) != "changed by user" || File.ReadAllText(unrelated) != "keep") throw new Exception("Modified or unrelated file was not preserved");
        var fourth = AutomaticBackupStore.Create(root, 2, state, settings, "{\"version\":1}");
        if (File.Exists(second.Path) || !File.Exists(third.Path) || !File.Exists(fourth.Path) || !File.Exists(first.Path) || fourth.Removed != 1) throw new Exception("Managed retention failed");
        File.WriteAllText(Path.Combine(managed, "index.json"), "{}");
        try { AutomaticBackupStore.Create(root, 2, state, settings, "{\"version\":1}"); throw new Exception("Invalid index accepted"); } catch (InvalidDataException) { }
        if (!File.Exists(third.Path) || !File.Exists(fourth.Path) || File.ReadAllText(unrelated) != "keep") throw new Exception("Invalid index changed files");
        Console.WriteLine("Automatic backup store: managed retention, modified/unrelated preservation, invalid index rejection passed."); return 0;
    }
    finally
    {
        if (Directory.Exists(managed)) { foreach (string file in Directory.EnumerateFiles(managed)) File.Delete(file); Directory.Delete(managed); }
        Directory.Delete(root);
    }
}

if (args.Contains("--backup-personalization-test") || args.Contains("--backup-personalization-large-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-personalization-backup-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root); string? previous = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR"); Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", root);
    try
    {
        byte[] image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lOUAAAAASUVORK5CYII=");
        bool largeFixture = args.Contains("--backup-personalization-large-test");
        string source = Path.Combine(root, "source.png");
        using (var stream = File.Create(source)) { stream.Write(image); if (largeFixture) stream.SetLength(65L * 1024 * 1024); }
        var item = BackgroundLibrary.Import(source); string asset = BackgroundLibrary.AssetPath(item), themeId = Guid.NewGuid().ToString();
        byte[] expectedHash; using (var stream = File.OpenRead(asset)) expectedHash = SHA256.HashData(stream);
        UserThemeStore.Upsert(new() { Id = themeId, Name = "Fixture", BasePreset = "horizon", BackgroundId = item.Id, Appearance = new(BackgroundScale: 1.4), Overrides = new() { ["base.accent"] = "#123456" } });
        var settings = new HorizonArchive.AppSettings.Settings { Theme = "custom:" + themeId, ThemeBackgroundMode = "default", ShowZoomNotice = false, GroupGarageModels = true,
            CatalogColumns = new() { Order = ["model", "action", "year", "make", "type", "class", "pi", "acquisition"], Hidden = ["year"] },
            GarageColumns = new() { Order = ["action", "model", "pi", "year", "make", "type", "class", "acquisition"], Hidden = ["type", "acquisition"] },
            SharedThemeBackground = new() { BackgroundId = item.Id, Background = new() { Scale = 1.5 }, CarPreview = new() { Mode = "custom", Color = "#abcdef" } } };
        HorizonArchive.AppSettings.Save(settings);
        var transferred = SettingsTransfer.Prepare(SettingsTransfer.Export(settings), new HorizonArchive.AppSettings.Settings());
        if (!transferred.GroupGarageModels || transferred.CatalogColumns.Order[0] != "model" || !transferred.CatalogColumns.Hidden.Contains("year") || transferred.GarageColumns.Order[2] != "pi" || !transferred.GarageColumns.Hidden.Contains("type")) throw new Exception("Settings transfer lost independent column configuration");
        var state = new StateStore.State(2, DateTimeOffset.UtcNow, new() { "fixture" }, new(), new());
        string archive = Path.Combine(root, "fixture.habackup"), unrelated = Path.Combine(root, "unrelated.txt"); File.WriteAllText(unrelated, "keep");
        ApplicationBackupOperations.Export(archive, state, settings, "{\"version\":1}");
        settings.ThemeBackgroundMode = "shared"; settings.ShowZoomNotice = true; settings.SharedThemeBackground = null; settings.GroupGarageModels = false; settings.CatalogColumns = new(); settings.GarageColumns = new(); HorizonArchive.AppSettings.Save(settings);
        var changed = UserThemeStore.Read(); changed.Themes[0].Overrides["base.accent"] = "#654321"; UserThemeStore.Save(changed); File.WriteAllBytes(asset, image.Concat(new byte[] { 1 }).ToArray());
        string stage = Path.Combine(root, "stage"), recovery = Path.Combine(root, RestoreStartupRecovery.DirectoryName); Directory.CreateDirectory(stage); Directory.CreateDirectory(recovery);
        ApplicationBackupPreparation.Prepared prepared; using (var stream = File.OpenRead(archive)) prepared = ApplicationBackupOperations.PrepareRestore(stream, settings, stage);
        ApplicationBackupOperations.CommitRestore(prepared, stage, root, recovery);
        var restored = HorizonArchive.AppSettings.Read(); var theme = UserThemeStore.Read().Themes.Single();
        if (!restored.GroupGarageModels || restored.CatalogColumns.Order[0] != "model" || !restored.CatalogColumns.Hidden.Contains("year") || restored.GarageColumns.Order[2] != "pi" || !restored.GarageColumns.Hidden.Contains("type") || restored.Theme != "custom:" + themeId || restored.ThemeBackgroundMode != "default" || restored.ShowZoomNotice || restored.SharedThemeBackground?.BackgroundId != item.Id || restored.SharedThemeBackground.Background.Scale != 1.5 || restored.SharedThemeBackground.CarPreview.Color != "#abcdef" || theme.Overrides["base.accent"] != "#123456" || theme.Appearance?.BackgroundScale != 1.4 || !HashMatches(asset, expectedHash) || File.ReadAllText(unrelated) != "keep") throw new Exception("Personalization backup restore mismatch");
        static bool HashMatches(string path, byte[] expected) { using var stream = File.OpenRead(path); return SHA256.HashData(stream).SequenceEqual(expected); }
        Console.WriteLine("Personalization backup: settings, shared background, theme, media and unrelated file preserved."); return 0;
    }
    finally
    {
        Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", previous);
        string tempBase = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(root).StartsWith(tempBase, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(root).StartsWith("ha-personalization-backup-", StringComparison.Ordinal)) throw new InvalidOperationException("Unsafe temporary path.");
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

if (args.Contains("--backup-operations-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-backup-operation-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", root);
    string target = Path.Combine(root, "backup.habackup"), stage = Path.Combine(root, "stage"), recovery = Path.Combine(root, RestoreStartupRecovery.DirectoryName);
    string? history = null;
    Directory.CreateDirectory(stage); Directory.CreateDirectory(recovery);
    try
    {
        var settings = new HorizonArchive.AppSettings.Settings { ProfilePath = @"C:\Private\save" };
        var state = new StateStore.State(2, DateTimeOffset.UtcNow, new() { "fixture" }, new(), new());
        File.WriteAllText(target, "previous-backup");
        try { ApplicationBackupOperations.Export(target, state, settings, "{\"version\":2}"); throw new Exception("Invalid export accepted"); } catch (InvalidDataException) { }
        if (File.ReadAllText(target) != "previous-backup") throw new Exception("Failed export replaced existing backup");
        ApplicationBackupOperations.Export(target, state, settings, "{\"version\":1,\"scroll\":{\"garage\":123}}");
        ApplicationBackupPreparation.Prepared prepared;
        using (var stream = File.OpenRead(target)) prepared = ApplicationBackupOperations.PrepareRestore(stream, settings, stage);
        File.WriteAllText(Path.Combine(root, "state.json"), "previous-state");
        ApplicationBackupOperations.CommitRestore(prepared, stage, root, recovery);
        var imported = JsonSerializer.Deserialize<StateStore.State>(File.ReadAllText(Path.Combine(root, "state.json")))!;
        if (!imported.Owned.Contains("fixture") || PendingUiRestore.Read(root) is null || RestoreStartupRecovery.RecoverIfNeeded(root)) throw new Exception("Backup operation restore failed");
        if (RestoreStartupRecovery.PrepareSlot(root) != recovery) throw new Exception("Unexpected recovery slot");
        history = Directory.GetDirectories(root, "restore-history-*", SearchOption.TopDirectoryOnly).Single();
        if (!File.Exists(Path.Combine(history, "journal.json")) || Directory.EnumerateFileSystemEntries(recovery).Any()) throw new Exception("Completed journal was not preserved");
        File.WriteAllText(Path.Combine(recovery, "unrelated.txt"), "keep");
        try { RestoreStartupRecovery.PrepareSlot(root); throw new Exception("Unknown recovery data accepted"); } catch (InvalidDataException) { }
        if (File.ReadAllText(Path.Combine(recovery, "unrelated.txt")) != "keep") throw new Exception("Unknown recovery data changed");
        Console.WriteLine("Backup operations: verified export, failed export preservation, staging and committed restore passed."); return 0;
    }
    finally
    {
        foreach (string directory in new[] { stage, recovery }) { foreach (string file in Directory.EnumerateFiles(directory)) File.Delete(file); Directory.Delete(directory); }
        if (history is not null) { foreach (string file in Directory.EnumerateFiles(history)) File.Delete(file); Directory.Delete(history); }
        foreach (string file in Directory.EnumerateFiles(root)) File.Delete(file); Directory.Delete(root);
    }
}

if (args.Contains("--restore-crash-child"))
{
    int start = Array.IndexOf(args, "--restore-crash-child");
    if (args.Length < start + 5) throw new ArgumentException("Four fixture paths required");
    string[] paths = args.Skip(start + 1).Take(4).Select(Path.GetFullPath).ToArray();
    string parent = Path.GetDirectoryName(paths[0])!, tempBase = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    if (!parent.StartsWith(tempBase, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(parent).StartsWith("ha-restore-crash-", StringComparison.Ordinal) || paths.Skip(1).Take(2).Any(p => !string.Equals(Path.GetDirectoryName(p), parent, StringComparison.OrdinalIgnoreCase)) || !string.Equals(paths[3], Path.Combine(paths[2], RestoreStartupRecovery.DirectoryName), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unsafe crash fixture paths");
    using var archive = new FileStream(paths[0], FileMode.Open, FileAccess.Read, FileShare.Read);
    var prepared = ApplicationBackupPreparation.Prepare(archive, new HorizonArchive.AppSettings.Settings(), paths[1]);
    BackupRestoreTransaction.Apply(prepared, paths[1], paths[2], paths[3], i => { if (i == 0) Environment.Exit(73); });
    throw new Exception("Crash simulation did not exit");
}

if (args.Contains("--backup-restore-crash-test"))
{
    string crashRoot = Path.Combine(Path.GetTempPath(), "ha-restore-crash-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(crashRoot);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", crashRoot);
    string archivePath = Path.Combine(crashRoot, "backup.zip"), crashStage = Path.Combine(crashRoot, "stage"), crashLive = Path.Combine(crashRoot, "live"), crashRecovery = Path.Combine(crashLive, RestoreStartupRecovery.DirectoryName);
    foreach (string directory in new[] { crashStage, crashLive, crashRecovery }) Directory.CreateDirectory(directory);
    try
    {
        var fixtureState = new StateStore.State(2, DateTimeOffset.UtcNow, new() { "incoming" }, new(), new());
        using (var stream = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write)) ApplicationBackup.Write(stream, ApplicationBackupSource.Collect(fixtureState, new HorizonArchive.AppSettings.Settings()));
        File.WriteAllText(Path.Combine(crashLive, "state.json"), "previous-state"); File.WriteAllText(Path.Combine(crashLive, "unrelated.txt"), "keep");
        var processInfo = new System.Diagnostics.ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        foreach (string arg in new[] { System.Reflection.Assembly.GetExecutingAssembly().Location, "--restore-crash-child", archivePath, crashStage, crashLive, crashRecovery }) processInfo.ArgumentList.Add(arg);
        using var child = System.Diagnostics.Process.Start(processInfo) ?? throw new Exception("Could not start crash test child");
        if (!child.WaitForExit(20000)) { child.Kill(); throw new TimeoutException("Crash test child timed out"); }
        if (child.ExitCode != 73 || !File.Exists(Path.Combine(crashRecovery, "journal.json")) || File.ReadAllText(Path.Combine(crashLive, "state.json")) == "previous-state") throw new Exception("Crash fixture did not stop after replacement");
        if (!RestoreStartupRecovery.RecoverIfNeeded(crashLive) || File.ReadAllText(Path.Combine(crashLive, "state.json")) != "previous-state" || File.ReadAllText(Path.Combine(crashLive, "unrelated.txt")) != "keep") throw new Exception("Crash recovery failed");
        File.WriteAllText(Path.Combine(crashLive, "state.json"), "user-update");
        if (RestoreStartupRecovery.RecoverIfNeeded(crashLive) || File.ReadAllText(Path.Combine(crashLive, "state.json")) != "user-update") throw new Exception("Completed rollback was repeated on next launch");
        Console.WriteLine("Backup restore: process termination after replacement recovered from journal."); return 0;
    }
    finally
    {
        foreach (string directory in new[] { crashStage, crashRecovery, crashLive }) { foreach (string file in Directory.EnumerateFiles(directory)) File.Delete(file); Directory.Delete(directory); }
        if (File.Exists(archivePath)) File.Delete(archivePath); Directory.Delete(crashRoot);
    }
}

if (args.Contains("--backup-restore-transaction-test"))
{
    string testRoot = Path.Combine(Path.GetTempPath(), "ha-restore-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(testRoot);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", testRoot);
    string live = Path.Combine(testRoot, "live"), stage = Path.Combine(testRoot, "stage"), recovery1 = Path.Combine(testRoot, "recovery1"), recovery2 = Path.Combine(testRoot, "recovery2"), recovery3 = Path.Combine(testRoot, "recovery3"), recovery4 = Path.Combine(testRoot, "recovery4");
    foreach (string directory in new[] { live, stage, recovery1, recovery2, recovery3, recovery4 }) Directory.CreateDirectory(directory);
    try
    {
        var current = new HorizonArchive.AppSettings.Settings { GameDirectory = @"C:\Private\Game", ProfilePath = @"C:\Private\Save" };
        var oldState = new StateStore.State(2, DateTimeOffset.UtcNow, new() { "fixture" }, new(), new());
        using var buffer = new MemoryStream(); ApplicationBackup.Write(buffer, ApplicationBackupSource.Collect(oldState, current, "{\"version\":1,\"scroll\":{\"garage\":45}}")); buffer.Position = 0;
        var prepared = ApplicationBackupPreparation.Prepare(buffer, current, stage);
        File.WriteAllText(Path.Combine(live, "state.json"), "previous-state");
        File.WriteAllText(Path.Combine(live, "settings.json"), "previous-settings");
        File.WriteAllText(Path.Combine(live, "backgrounds.json"), "previous-backgrounds");
        File.WriteAllText(Path.Combine(live, "ui-preferences.pending.json"), "{\"version\":1}");
        File.WriteAllText(Path.Combine(live, "unrelated.txt"), "leave-alone");
        try { BackupRestoreTransaction.Apply(prepared with { UiPreferences = null }, stage, live, recovery1); throw new Exception("Inconsistent UI preferences accepted"); } catch (InvalidDataException) { }
        if (File.Exists(Path.Combine(recovery1, "journal.json")) || File.ReadAllText(Path.Combine(live, "state.json")) != "previous-state") throw new Exception("Inconsistent restore changed live data");
        try { BackupRestoreTransaction.Apply(prepared, stage, live, recovery1, i => { if (i == 2) throw new IOException("simulated write failure"); }); throw new Exception("Injected failure was ignored"); } catch (IOException) { }
        if (File.ReadAllText(Path.Combine(live, "state.json")) != "previous-state" || File.ReadAllText(Path.Combine(live, "settings.json")) != "previous-settings" || File.Exists(Path.Combine(live, "custom-themes.json")) || File.ReadAllText(Path.Combine(live, "unrelated.txt")) != "leave-alone") throw new Exception("Rollback lost or altered data");
        if (BackupRestoreTransaction.Recover(live, recovery1)) throw new Exception("Completed rollback was repeated");
        try { BackupRestoreTransaction.Apply(prepared, stage, live, recovery4, i => { if (i == prepared.Files.Count - 1) throw new IOException("simulated late failure"); }); throw new Exception("Late failure was ignored"); } catch (IOException) { }
        if (File.ReadAllText(Path.Combine(live, "ui-preferences.pending.json")) != "{\"version\":1}" || File.ReadAllText(Path.Combine(live, "state.json")) != "previous-state") throw new Exception("Late rollback lost UI preferences");
        BackupRestoreTransaction.Apply(prepared, stage, live, recovery2);
        var restored = JsonSerializer.Deserialize<StateStore.State>(File.ReadAllText(Path.Combine(live, "state.json")))!;
        var restoredSettings = JsonSerializer.Deserialize<HorizonArchive.AppSettings.Settings>(File.ReadAllText(Path.Combine(live, "settings.json")))!;
        if (!restored.Owned.Contains("fixture") || restoredSettings.ProfilePath != current.ProfilePath || File.ReadAllText(Path.Combine(live, "unrelated.txt")) != "leave-alone" || BackupRestoreTransaction.Recover(live, recovery2)) throw new Exception("Committed restore incorrect");
        var pending = PendingUiRestore.Read(live) ?? throw new Exception("Missing pending preferences");
        if (PendingUiRestore.Acknowledge(live, new string('0', 64)) || PendingUiRestore.Read(live) is null || !PendingUiRestore.Acknowledge(live, pending.Digest) || PendingUiRestore.Read(live) is not null) throw new Exception("UI preference acknowledgement failed");
        try { BackupRestoreTransaction.Apply(prepared, stage, live, recovery3, i => { if (i == 0) { File.WriteAllText(Path.Combine(live, "state.json"), "external-change"); throw new IOException("simulated concurrent modification"); } }); throw new Exception("Conflict was ignored"); } catch (AggregateException) { }
        if (File.ReadAllText(Path.Combine(live, "state.json")) != "external-change" || !File.Exists(Path.Combine(recovery3, "journal.json"))) throw new Exception("Conflicting change or recovery journal lost");
        string managedRecovery = Path.Combine(live, RestoreStartupRecovery.DirectoryName);
        Directory.Move(recovery3, managedRecovery);
        try
        {
            try { RestoreStartupRecovery.RecoverIfNeeded(live); throw new Exception("Conflicting startup recovery succeeded"); } catch (IOException) { }
            if (File.ReadAllText(Path.Combine(live, "state.json")) != "external-change" || !File.Exists(Path.Combine(managedRecovery, "journal.json"))) throw new Exception("Startup recovery changed conflicting data");
        }
        finally { Directory.Move(managedRecovery, recovery3); }
        Console.WriteLine("Backup restore: staging, rollback, idempotence, commit and conflicting-change preservation passed."); return 0;
    }
    finally
    {
        foreach (string directory in new[] { live, stage, recovery1, recovery2, recovery3, recovery4 }) { foreach (string file in Directory.EnumerateFiles(directory)) File.Delete(file); Directory.Delete(directory); }
        Directory.Delete(testRoot);
    }
}

if (args.Contains("--application-backup-source-test"))
{
    string backupRoot = Path.Combine(Path.GetTempPath(), "ha-backup-source-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(backupRoot);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", backupRoot);
    string localeDir = Path.Combine(backupRoot, "locales"), cachePath = Path.Combine(backupRoot, "cache-private.txt"); Directory.CreateDirectory(localeDir);
    string? importedAsset = null;
    try
    {
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lOUAAAAASUVORK5CYII=");
        var imageItem = BackgroundLibrary.ImportBytes("fixture.png", png); importedAsset = BackgroundLibrary.AssetPath(imageItem);
        string fixtureThemeId = Guid.NewGuid().ToString();
        UserThemeStore.Upsert(new UserThemeStore.Theme { Id = fixtureThemeId, Name = "Fixture", BasePreset = "horizon", BackgroundId = imageItem.Id,
            Appearance = new(BackgroundScale: 1.4, SurfaceOpacity: .8, DimColor: "#123456"), Overrides = new() { ["base.accent"] = "#123456" } });
        var catalogCars = Enumerable.Range(0, 500).Select(i => new Car { Name = "Fixture " + i }).ToList();
        File.WriteAllText(Path.Combine(localeDir, "en.json"), "{}"); File.WriteAllText(Path.Combine(backupRoot, "catalog.json"), JsonSerializer.Serialize(new CatalogStore.Snapshot(1, DateTimeOffset.UtcNow, catalogCars))); File.WriteAllText(cachePath, "not-in-backup");
        var settings = new HorizonArchive.AppSettings.Settings { GameDirectory = @"C:\Private\Game", ProfilePath = @"C:\Private\Save", GroupGarageModels = true, RememberWindow = false, Theme = "custom:" + fixtureThemeId, ThemeBackgroundMode = "default", ShowZoomNotice = false,
            CatalogColumns = new() { Order = ["model", "action", "year", "make", "type", "class", "pi", "acquisition"], Hidden = ["year"] },
            GarageColumns = new() { Hidden = ["type", "acquisition"] }, WindowPlacement = new() { Left = 80, Top = 70, Right = 1080, Bottom = 770, Maximized = true },
            SharedThemeBackground = new() { BackgroundId = imageItem.Id, Background = new() { Scale = 1.5 }, CarPreview = new() { Mode = "custom", Color = "#123456" } } };
        var state = new StateStore.State(2, DateTimeOffset.UtcNow, new(), new(), new());
        const string uiFixture = "{\"version\":1,\"filters\":{\"catalog\":{\"search\":\"mazda\"}},\"sorting\":{\"garage\":{\"key\":\"pi\",\"ascending\":false}},\"scroll\":{\"garage\":120.5,\"catalogTable\":500,\"catalogTableX\":40,\"garageTable\":300,\"garageTableX\":30},\"radarReference\":[\"3\",\"7\"]}";
        UiPreferenceBackup.Validate(uiFixture);
        foreach (string invalid in new[] { "{}", "{\"version\":2}", "{\"version\":1,\"cache\":{}}", "{\"version\":1,\"version\":1}", "{\"version\":1,\"scroll\":{\"garage\":-1}}", "{\"version\":1,\"sorting\":{\"catalog\":{\"key\":\"other\",\"ascending\":true}}}", "{\"version\":1,\"filters\":{\"catalog\":{\"garage-search\":\"x\"}}}", "{\"version\":1,\"radarReference\":[\"3\"]}", "{\"version\":1,\"radarReference\":[\"3\",7]}" })
        { try { UiPreferenceBackup.Validate(invalid); throw new Exception("Invalid UI preference accepted"); } catch (InvalidDataException) { } }
        var parts = ApplicationBackupSource.Collect(state, settings, uiFixture);
        using var buffer = new MemoryStream(); ApplicationBackup.Write(buffer, parts); buffer.Position = 0;
        var manifest = ApplicationBackup.Verify(buffer);
        if (manifest.Entries.Count != 8 || manifest.Entries.Any(x => x.Name.Contains("cache", StringComparison.OrdinalIgnoreCase))) throw new Exception("Unexpected backup content");
        buffer.Position = 0; var inspected = ApplicationBackupInspection.Inspect(buffer, settings);
        if (inspected.Backgrounds.Items.Count != 1 || inspected.Themes.Themes.Count != 1 || inspected.Settings.ProfilePath != settings.ProfilePath ||
            !inspected.Settings.GroupGarageModels || inspected.Settings.RememberWindow || inspected.Settings.ShowZoomNotice || inspected.Settings.ThemeBackgroundMode != "default" || inspected.Settings.Theme != "custom:" + fixtureThemeId || inspected.Themes.Themes[0].BackgroundId != imageItem.Id || inspected.Themes.Themes[0].Appearance?.BackgroundScale != 1.4 || inspected.Themes.Themes[0].Overrides["base.accent"] != "#123456" || inspected.Settings.WindowPlacement?.Maximized != true || inspected.Settings.SharedThemeBackground?.BackgroundId != imageItem.Id ||
            inspected.Settings.CatalogColumns.Order[0] != "model" || !inspected.Settings.CatalogColumns.Hidden.Contains("year") ||
            !inspected.Settings.GarageColumns.Hidden.Contains("type")) throw new Exception("Semantic inspection or settings preservation failed");
        string preparationDir = Path.Combine(backupRoot, "prepared"); Directory.CreateDirectory(preparationDir);
        try
        {
            byte[] themeHash = SHA256.HashData(File.ReadAllBytes(Path.Combine(backupRoot, "custom-themes.json")));
            buffer.Position = 0; var prepared = ApplicationBackupPreparation.Prepare(buffer, settings, preparationDir);
            if (prepared.Files.Count != 8 || prepared.UiPreferences != uiFixture || !prepared.Files.Any(x => x.RelativeTarget == "ui-preferences.pending.json") || !prepared.Files.Any(x => x.RelativeTarget == "state.json") || !prepared.Files.Any(x => x.RelativeTarget.StartsWith("background-assets/", StringComparison.Ordinal))) throw new Exception("Backup preparation omitted data");
            var stagedSettings = JsonSerializer.Deserialize<HorizonArchive.AppSettings.Settings>(File.ReadAllText(prepared.Files.Single(x => x.RelativeTarget == "settings.json").StagedPath))!;
            if (stagedSettings.ProfilePath != settings.ProfilePath || stagedSettings.GameDirectory != settings.GameDirectory || !stagedSettings.GroupGarageModels || stagedSettings.ShowZoomNotice || stagedSettings.ThemeBackgroundMode != "default" || stagedSettings.Theme != "custom:" + fixtureThemeId || stagedSettings.SharedThemeBackground?.BackgroundId != imageItem.Id || stagedSettings.CatalogColumns.Order[0] != "model" || !stagedSettings.GarageColumns.Hidden.Contains("type") || !themeHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(Path.Combine(backupRoot, "custom-themes.json"))))) throw new Exception("Preparation changed live data or local paths");
            foreach (var file in prepared.Files) File.Delete(file.StagedPath);
            File.WriteAllText(Path.Combine(preparationDir, "unrelated.txt"), "keep");
            try { buffer.Position = 0; ApplicationBackupPreparation.Prepare(buffer, settings, preparationDir); throw new Exception("Nonempty staging directory accepted"); } catch (InvalidDataException) { }
            if (File.ReadAllText(Path.Combine(preparationDir, "unrelated.txt")) != "keep") throw new Exception("Unrelated staging data changed");
            File.Delete(Path.Combine(preparationDir, "unrelated.txt"));
        }
        finally { foreach (string file in Directory.EnumerateFiles(preparationDir, "*.part")) File.Delete(file); Directory.Delete(preparationDir); }
        buffer.Position = 0; using (var zip = new ZipArchive(buffer, ZipArchiveMode.Read, true))
        {
            using var reader = new StreamReader(zip.GetEntry("settings.json")!.Open());
            if (reader.ReadToEnd().Contains("Private", StringComparison.Ordinal)) throw new Exception("Private path included in backup");
        }
        static byte[] Pack(IEnumerable<ApplicationBackup.Input> entries) { using var stream = new MemoryStream(); ApplicationBackup.Write(stream, entries.ToArray()); return stream.ToArray(); }
        static ApplicationBackup.Input TextPart(string name, string text) => new(name, () => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text), writable: false));
        static void RejectSemantic(byte[] bytes, HorizonArchive.AppSettings.Settings current) { try { ApplicationBackupInspection.Inspect(new MemoryStream(bytes), current); throw new Exception("Invalid semantic backup accepted"); } catch (Exception ex) when (ex is InvalidDataException or JsonException) { } }
        RejectSemantic(Pack(parts.Where(p => !p.Name.StartsWith("media/", StringComparison.Ordinal))), settings);
        RejectSemantic(Pack(parts.Select(p => p.Name == "garage.json" ? TextPart(p.Name, "{}") : p)), settings);
        RejectSemantic(Pack(parts.Select(p => p.Name == "ui-preferences.json" ? TextPart(p.Name, "{\"version\":1,\"cache\":{}}") : p)), settings);
        RejectSemantic(Pack(parts.Select(p => p.Name.StartsWith("media/", StringComparison.Ordinal) ? TextPart(p.Name, "not an image") : p)), settings);
        string germanSettings = SettingsTransfer.Export(settings).Replace("\"Language\": \"ru\"", "\"Language\": \"de\"");
        var germanParts = parts.Select(p => p.Name == "settings.json" ? TextPart(p.Name, germanSettings) : p).Append(TextPart("locales/de.json", "{\"settings.title\":\"Einstellungen\"}"));
        if (ApplicationBackupInspection.Inspect(new MemoryStream(Pack(germanParts)), settings).Settings.Language != "de") throw new Exception("Archived user language rejected");
        RejectSemantic(Pack(germanParts.Where(p => p.Name != "locales/de.json")), settings);
        File.Delete(importedAsset); importedAsset = null;
        try { ApplicationBackupSource.Collect(state, settings); throw new Exception("Missing background accepted"); } catch (FileNotFoundException) { }
        Console.WriteLine("Backup sources: garage, settings, themes, background, catalog and locale included; private path/cache excluded; missing media rejected."); return 0;
    }
    finally
    {
        if (importedAsset is not null && File.Exists(importedAsset)) File.Delete(importedAsset);
        foreach (var name in new[] { "backgrounds.json", "custom-themes.json", "catalog.json", "cache-private.txt" }) { string file = Path.Combine(backupRoot, name); if (File.Exists(file)) File.Delete(file); }
        string locale = Path.Combine(localeDir, "en.json"); if (File.Exists(locale)) File.Delete(locale); Directory.Delete(localeDir);
        string assetsDir = Path.Combine(backupRoot, "background-assets"); if (Directory.Exists(assetsDir)) Directory.Delete(assetsDir);
        Directory.Delete(backupRoot);
    }
}

if (args.Contains("--application-backup-format-test"))
{
    byte[] garageBytes = System.Text.Encoding.UTF8.GetBytes("garage fixture");
    var backupInputs = new[] { "garage.json", "settings.json", "themes.json", "backgrounds.json", "media/0123456789abcdef0123456789abcdef.png", "locales/ru.json" }
        .Select(name => new ApplicationBackup.Input(name, () => new MemoryStream(garageBytes, writable: false))).ToArray();
    using var backupBuffer = new MemoryStream(); var made = ApplicationBackup.Write(backupBuffer, backupInputs);
    backupBuffer.Position = 0; var verified = ApplicationBackup.Verify(backupBuffer);
    if (made.Entries.Count != 6 || verified.Entries.Count != 6) throw new Exception("Backup roundtrip failed");
    static void RejectBackup(byte[] bytes) { try { ApplicationBackup.Verify(new MemoryStream(bytes)); throw new Exception("Bad backup accepted"); } catch (InvalidDataException) { } }
    byte[] goodBackup = backupBuffer.ToArray();
    using (var altered = new MemoryStream())
    {
        altered.Write(goodBackup); altered.Position = 0;
        using (var archive = new ZipArchive(altered, ZipArchiveMode.Update, true))
        { archive.GetEntry("garage.json")!.Delete(); using var s = archive.CreateEntry("garage.json").Open(); s.Write(new byte[garageBytes.Length]); }
        RejectBackup(altered.ToArray());
    }
    using (var traversal = new MemoryStream())
    {
        traversal.Write(goodBackup); traversal.Position = 0;
        using (var archive = new ZipArchive(traversal, ZipArchiveMode.Update, true)) { using var s = archive.CreateEntry("../settings.json").Open(); s.WriteByte(42); }
        RejectBackup(traversal.ToArray());
    }
    using (var duplicate = new MemoryStream())
    {
        duplicate.Write(goodBackup); duplicate.Position = 0;
        using (var archive = new ZipArchive(duplicate, ZipArchiveMode.Update, true)) { using var s = archive.CreateEntry("garage.json").Open(); s.WriteByte(42); }
        RejectBackup(duplicate.ToArray());
    }
    try { ApplicationBackup.Write(new MemoryStream(), backupInputs.Take(3).ToArray()); throw new Exception("Incomplete backup accepted"); } catch (InvalidDataException) { }
    Console.WriteLine("Application backup: roundtrip, checksum, traversal, duplicates and required entries passed."); return 0;
}

if (args.Contains("--hold-watch-test-state"))
{
    int lockIndex = Array.IndexOf(args, "--hold-watch-test-state");
    if (lockIndex + 1 >= args.Length) throw new ArgumentException("State file required");
    string lockPath = Path.GetFullPath(args[lockIndex + 1]), parent = Path.GetDirectoryName(lockPath)!;
    string tempBase = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    if (!parent.StartsWith(tempBase, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(parent).StartsWith("ha-watch-garage-", StringComparison.Ordinal) || Path.GetFileName(lockPath) != "state.json") throw new InvalidOperationException("Unsafe lock target");
    using var lockedState = new FileStream(lockPath, FileMode.Open, FileAccess.Read, FileShare.None);
    Console.WriteLine("LOCKED"); Console.Out.Flush(); Console.ReadLine(); return 0;
}

if (args.Contains("--watch-fixture"))
{
    int watchIndex = Array.IndexOf(args, "--watch-fixture");
    if (watchIndex + 1 >= args.Length) throw new ArgumentException("Fixture destination required");
    string watchDestination = Path.GetFullPath(args[watchIndex + 1]);
    string watchParent = Path.GetDirectoryName(watchDestination)!;
    string tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    if (!watchParent.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(watchParent).StartsWith("ha-watch-garage-", StringComparison.Ordinal)) throw new InvalidOperationException("Unsafe fixture destination");
    var watchProfiles = GarageDiscovery.FindProfiles();
    if (watchProfiles.Count != 1) throw new InvalidOperationException("Fixture requires exactly one detected profile");
    byte[] sourceBytes = File.ReadAllBytes(watchProfiles[0].Path);
    File.WriteAllBytes(watchDestination, sourceBytes);
    if (!SHA256.HashData(sourceBytes).SequenceEqual(SHA256.HashData(File.ReadAllBytes(watchProfiles[0].Path)))) throw new IOException("Original profile changed during fixture creation");
    Console.WriteLine("Copied one profile to isolated test fixture; original hash unchanged."); return 0;
}

if (args.Contains("--profile-source-test"))
{
    string sourceTestDir = Path.Combine(Path.GetTempPath(), "ha-profile-source-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(sourceTestDir);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", sourceTestDir);
    string testSettings = Path.Combine(sourceTestDir, "settings.json");
    try
    {
        var sourceProfiles = GarageDiscovery.FindProfiles();
        string missingPath = Path.Combine(sourceTestDir, "missing-profile");
        var localSettings = new HorizonArchive.AppSettings.Settings { ProfilePath = missingPath };
        var sourceExport = SettingsTransfer.Export(localSettings);
        if (sourceExport.Contains(missingPath, StringComparison.OrdinalIgnoreCase)) throw new Exception("Profile path leaked in export");
        var sourceImported = SettingsTransfer.Prepare(sourceExport, localSettings);
        if (sourceImported.ProfilePath != missingPath) throw new Exception("Local profile path lost during import");
        HorizonArchive.AppSettings.Save(localSettings);
        if (GarageDiscovery.FindProfiles().Count != 0) throw new Exception("Unavailable selected profile fell back to automatic discovery");
        if (sourceProfiles.Count > 0)
        {
            var actual = sourceProfiles[0]; byte[] sourceHash = SHA256.HashData(File.ReadAllBytes(actual.Path));
            localSettings.ProfilePath = actual.Path; HorizonArchive.AppSettings.Save(localSettings);
            var selected = GarageDiscovery.FindProfiles();
            if (selected.Count != 1 || !string.Equals(selected[0].Path, actual.Path, StringComparison.OrdinalIgnoreCase)) throw new Exception("Selected profile not preferred");
            if (!sourceHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(actual.Path)))) throw new Exception("Selected source changed");
        }
        Console.WriteLine($"Profile source: local-only transfer, unavailable path and selection passed; real candidates checked: {sourceProfiles.Count}."); return 0;
    }
    finally { if (File.Exists(testSettings)) File.Delete(testSettings); Directory.Delete(sourceTestDir); }
}

if (args.Contains("--save-monitor-test"))
{
    string monitorDir = Path.Combine(Path.GetTempPath(), "ha-monitor-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(monitorDir);
    string monitorPath = Path.Combine(monitorDir, "profile.bin"); File.WriteAllText(monitorPath, "initial");
    int calls = 0, concurrent = 0, maxConcurrent = 0;
    var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var secondFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var thirdStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var errors = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
    try
    {
        await using (var monitor = new SaveChangeMonitor(monitorPath, TimeSpan.FromMilliseconds(250), async token =>
        {
            int current = Interlocked.Increment(ref concurrent); maxConcurrent = Math.Max(maxConcurrent, current);
            int number = Interlocked.Increment(ref calls);
            try
            {
                if (number == 1) { firstStarted.TrySetResult(); await releaseFirst.Task.WaitAsync(token); }
                if (number == 2) secondFinished.TrySetResult();
                if (number == 3) { thirdStarted.TrySetResult(); await Task.Delay(Timeout.Infinite, token); }
            }
            finally { Interlocked.Decrement(ref concurrent); }
        }, errors.Enqueue))
        {
            for (int i = 0; i < 5; i++) { File.AppendAllText(monitorPath, "x"); await Task.Delay(35); }
            await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(8));
            for (int i = 0; i < 3; i++) { File.AppendAllText(monitorPath, "y"); await Task.Delay(35); }
            await Task.Delay(400);
            if (Volatile.Read(ref calls) != 1) throw new Exception("Overlapping monitor callbacks");
            releaseFirst.TrySetResult();
            await secondFinished.Task.WaitAsync(TimeSpan.FromSeconds(8)); await Task.Delay(500);
            if (calls != 2 || maxConcurrent != 1 || !errors.IsEmpty) throw new Exception($"Monitor coalescing failed: calls={calls}, max={maxConcurrent}, errors={errors.Count}");
            File.AppendAllText(monitorPath, "z"); await thirdStarted.Task.WaitAsync(TimeSpan.FromSeconds(8));
        }
        if (Volatile.Read(ref concurrent) != 0 || !errors.IsEmpty) throw new Exception("Monitor did not cancel its callback on disposal");
        Console.WriteLine("File monitor: burst coalescing, queued update, serial callbacks and disposal passed."); return 0;
    }
    finally { releaseFirst.TrySetResult(); if (File.Exists(monitorPath)) File.Delete(monitorPath); Directory.Delete(monitorDir); }
}

if (args.Contains("--garage-disk-failure-test"))
{
    string testDir = Path.Combine(Path.GetTempPath(), "ha-commit-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(testDir);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", testDir);
    string statePath = Path.Combine(testDir, "state.json");
    GarageReader.GarageEntry Entry(long id, string name) => new(id, id, "C", 413, 301, null, name, name, "Test", 2000, false, Array.Empty<GarageMetadata.Upgrade>(), Array.Empty<GarageReader.PurchasedPart>());
    try
    {
        var oldGarage = new List<GarageReader.GarageEntry> { Entry(1, "old") };
        StateStore.CommitGarage(oldGarage, new());
        byte[] beforeHash = SHA256.HashData(File.ReadAllBytes(statePath));
        var liveGarage = oldGarage;
        bool blocked = false;
        using (var locked = new FileStream(statePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { liveGarage = StateStore.CommitGarage(new[] { Entry(2, "new") }, new()); }
            catch (IOException) { blocked = true; }
        }
        if (!blocked || liveGarage[0].Name != "old" || !beforeHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(statePath)))) throw new Exception("Locked file failure altered existing state");
        if (Directory.EnumerateFiles(testDir, "*.tmp").Any()) throw new Exception("Temporary file leaked after failure");
        Console.WriteLine("Locked state file: old live garage and disk bytes preserved; temporary file removed."); return 0;
    }
    finally { if (File.Exists(statePath)) File.Delete(statePath); Directory.Delete(testDir); }
}

if (args.Contains("--save-stability-test"))
{
    string stablePath = Path.Combine(Path.GetTempPath(), "ha-save-stability-" + Guid.NewGuid().ToString("N"));
    try
    {
        File.WriteAllText(stablePath, "first"); File.SetLastWriteTimeUtc(stablePath, DateTime.UtcNow.AddSeconds(-10));
        var stable = await SaveStability.WaitAsync(stablePath);
        File.AppendAllText(stablePath, "changed");
        if (SaveStability.Read(stablePath) == stable) throw new Exception("Save change was not detected");
        File.SetLastWriteTimeUtc(stablePath, DateTime.UtcNow.AddSeconds(-10));
        var waiting = SaveStability.WaitAsync(stablePath);
        await Task.Delay(350); File.AppendAllText(stablePath, "during-wait");
        var afterChange = await waiting;
        if (afterChange != SaveStability.Read(stablePath) || afterChange.Length <= stable.Length) throw new Exception("Changing save was accepted prematurely");
        File.Delete(stablePath);
        try { await SaveStability.WaitAsync(stablePath); throw new Exception("Missing save accepted"); } catch (IOException) { }
        Console.WriteLine("Save stability: stable file, changed file and temporary unavailability passed."); return 0;
    }
    finally { if (File.Exists(stablePath)) File.Delete(stablePath); }
}

if (args.Contains("--garage-commit-test"))
{
    GarageReader.GarageEntry Entry(long id, string name) => new(id, id, "C", 413, 301, null, name, name, "Test", 2000, false, Array.Empty<GarageMetadata.Upgrade>(), Array.Empty<GarageReader.PurchasedPart>());
    var currentGarage = new List<GarageReader.GarageEntry> { Entry(1, "old") };
    var incomingGarage = new List<GarageReader.GarageEntry> { Entry(2, "new"), Entry(3, "new") };
    var manual = new Dictionary<string, bool> { ["new"] = false, ["manual"] = true };
    try { currentGarage = StateStore.CommitGarage(incomingGarage, manual, _ => throw new IOException("simulated failure")); throw new Exception("Failure was ignored"); }
    catch (IOException) { }
    if (currentGarage.Count != 1 || currentGarage[0].Name != "old" || incomingGarage.Count != 2 || manual.Count != 2) throw new Exception("Failed write changed live input");
    StateStore.State? writtenState = null;
    currentGarage = StateStore.CommitGarage(incomingGarage, manual, state => writtenState = state);
    if (currentGarage.Count != 2 || writtenState is null || writtenState.Garage.Count != 2 || writtenState.Owned.Contains("new") || !writtenState.Owned.Contains("manual")) throw new Exception("Commit lost duplicates or overrides");
    Console.WriteLine("Garage commit: failed write preserves live state; duplicates and manual overrides passed."); return 0;
}

if (args.Contains("--unit-settings-test"))
{
    var legacyUnits = JsonSerializer.Deserialize<HorizonArchive.AppSettings.Settings>("{\"SchemaVersion\":1,\"LengthUnit\":\"cm\"}")!;
    if (!UnitPreferences.IsValid(legacyUnits.Units, legacyUnits.LengthUnit) || legacyUnits.LengthUnit != "cm" || legacyUnits.Units.Preset != "custom") throw new Exception("Legacy units failed");
    var metricUnits = new UnitPreferences { Preset = "metric" };
    if (!UnitPreferences.IsValid(metricUnits, "mm") || UnitPreferences.IsValid(metricUnits, "in")) throw new Exception("Metric preset validation failed");
    var imperialUnits = new UnitPreferences { Preset = "imperial", Speed = "mph", Power = "hp", Torque = "lb-ft", Mass = "lb", Pressure = "psi", Temperature = "F", Distance = "mi" };
    if (!UnitPreferences.IsValid(imperialUnits, "in") || UnitPreferences.IsValid(imperialUnits, "mm")) throw new Exception("Imperial preset validation failed");
    legacyUnits.Units = imperialUnits; legacyUnits.LengthUnit = "in";
    var unitsRoundtrip = SettingsTransfer.Prepare(SettingsTransfer.Export(legacyUnits), new HorizonArchive.AppSettings.Settings());
    if (unitsRoundtrip.Units.Speed != "mph" || unitsRoundtrip.Units.Preset != "imperial" || unitsRoundtrip.LengthUnit != "in") throw new Exception("Unit settings transfer failed");
    var unitBridge = JsonSerializer.Deserialize<UnitPreferences>("{\"preset\":\"metric\",\"speed\":\"km/h\",\"power\":\"kW\",\"torque\":\"Nm\",\"mass\":\"kg\",\"pressure\":\"bar\",\"temperature\":\"C\",\"distance\":\"km\"}", new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    if (!UnitPreferences.IsValid(unitBridge, "mm")) throw new Exception("Unit WebView payload failed");
    Console.WriteLine("Units: legacy, presets, validation, transfer and WebView payload passed."); return 0;
}

if (args.Contains("--shortcut-settings-test"))
{
    var shortcutBefore = JsonSerializer.Deserialize<HorizonArchive.AppSettings.Settings>("{\"SchemaVersion\":1}")!;
    if (!ShortcutBindings.IsValid(shortcutBefore.Shortcuts) || shortcutBefore.Shortcuts.Count != 0) throw new Exception("Legacy settings failed");
    shortcutBefore.Shortcuts["garage"] = new ShortcutBindings.Binding { Code = "KeyG", Ctrl = true };
    shortcutBefore.Shortcuts["catalog"] = null;
    var transfer = SettingsTransfer.Export(shortcutBefore);
    var shortcutAfter = SettingsTransfer.Prepare(transfer, new HorizonArchive.AppSettings.Settings());
    if (shortcutAfter.Shortcuts["garage"]?.Code != "KeyG" || shortcutAfter.Shortcuts["catalog"] is not null) throw new Exception("Shortcut transfer failed");
    shortcutAfter.Shortcuts["other"] = new ShortcutBindings.Binding { Code = "KeyG", Ctrl = true };
    if (ShortcutBindings.IsValid(shortcutAfter.Shortcuts)) throw new Exception("Duplicate accepted");
    shortcutAfter.Shortcuts["other"] = new ShortcutBindings.Binding { Code = "Digit0", Ctrl = true };
    if (ShortcutBindings.IsValid(shortcutAfter.Shortcuts)) throw new Exception("Reserved shortcut accepted");
    var bridge = JsonSerializer.Deserialize<Dictionary<string, ShortcutBindings.Binding?>>("{\"garage\":{\"code\":\"KeyG\",\"ctrl\":true,\"alt\":false,\"shift\":true,\"meta\":false}}", new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    if (!ShortcutBindings.IsValid(bridge) || bridge!["garage"]?.Shift != true) throw new Exception("WebView shortcut payload failed");
    Console.WriteLine("Shortcut settings: legacy, export/import, conflicts and reserved keys passed."); return 0;
}

if (args.Contains("--upgrade-length-live-test"))
{
    var dimensionProfiles = GarageDiscovery.FindProfiles();
    if (dimensionProfiles.Count != 1) throw new InvalidOperationException("Live test requires exactly one discovered profile.");
    string dimensionProfile = dimensionProfiles[0].Path, root = GarageDiscovery.FindGameRoot();
    string game = Path.Combine(root, "media", "Stripped", "gamedbRC.slt");
    byte[] profileHash = SHA256.HashData(File.ReadAllBytes(dimensionProfile)), gameHash = SHA256.HashData(File.ReadAllBytes(game));
    var dimensionEntries = GarageReader.Read(dimensionProfile, root);
    var parts = dimensionEntries.SelectMany(entry => entry.Upgrades).Where(part => part.Slot is "TireWidthFront" or "TireWidthRear" or "RimSizeFront" or "RimSizeRear").ToArray();
    int checkedParts = 0;
    foreach (var part in parts)
    {
        if (part.Details is null) continue;
        var rim = part.Slot.StartsWith("Rim", StringComparison.Ordinal);
        string suffix = rim ? "″" : " мм";
        if (!part.Details.EndsWith(suffix, StringComparison.Ordinal) || !int.TryParse(part.Details[..^suffix.Length], out int raw)) throw new Exception("Unexpected dimension format");
        if (Math.Abs((part.LengthMillimeters ?? double.NaN) - raw * (rim ? 25.4 : 1)) > 1e-8 || part.LengthMillimeters is null) throw new Exception("Dimension mismatch");
        checkedParts++;
    }
    if (checkedParts == 0) throw new Exception("No dimensions found to validate");
    if (!profileHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(dimensionProfile))) || !gameHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(game)))) throw new Exception("Source files changed during test");
    Console.WriteLine($"Live upgrade dimensions passed: {checkedParts}; source hashes unchanged."); return 0;
}

if (args.Contains("--upgrade-length-test"))
{
    var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
    var old = JsonSerializer.Deserialize<GarageMetadata.Upgrade>("{\"slot\":\"RimSizeFront\",\"partId\":1,\"name\":\"Wheel\",\"iconPath\":\"\",\"details\":\"20″\"}", options)!;
    if (old.LengthMillimeters is not null || old.Details != "20″") throw new Exception("Legacy upgrade failed");
    var upgraded = old with { LengthMillimeters = 508 };
    var lengthJson = JsonSerializer.Serialize(upgraded, options);
    var roundtrip = JsonSerializer.Deserialize<GarageMetadata.Upgrade>(lengthJson, options)!;
    if (roundtrip.LengthMillimeters != 508 || roundtrip.Details != "20″" || !lengthJson.Contains("\"lengthMillimeters\":508")) throw new Exception("Upgrade length roundtrip failed");
    Console.WriteLine("Upgrade length: legacy and camelCase roundtrip passed."); return 0;
}

if (args.Contains("--settings-transfer-test"))
{
    var source = new HorizonArchive.AppSettings.Settings { GameDirectory = @"C:\Private\Game", AutoBackupDirectory = @"C:\Private\Backups", AutoBackupEnabled = true, AutoBackupCount = 8, Density = "compact", RememberFilters = true, SolidBackgroundColor = "#123456", ShowZoomNotice = false };
    var transferJson = SettingsTransfer.Export(source);
    if (transferJson.Contains("Private") || source.GameDirectory is null) throw new Exception("Game path leaked or original mutated");
    var current = new HorizonArchive.AppSettings.Settings { GameDirectory = @"D:\LocalGame", AutoBackupDirectory = @"D:\LocalBackups", Extra = new() { ["FutureField"] = JsonDocument.Parse("42").RootElement.Clone() } };
    var imported = SettingsTransfer.Prepare(transferJson, current);
    if (imported.GameDirectory != current.GameDirectory || imported.AutoBackupDirectory != current.AutoBackupDirectory || !imported.AutoBackupEnabled || imported.AutoBackupCount != 8 || imported.Density != "compact" || !imported.RememberFilters || imported.ShowZoomNotice || !new HorizonArchive.AppSettings.Settings().ShowZoomNotice || imported.SolidBackgroundColor != "#123456" || imported.Extra?["FutureField"].GetInt32() != 42) throw new Exception("Settings transfer roundtrip");
    foreach (string invalid in new[] { "{}", transferJson.Replace("HorizonArchiveSettings", "Other"), transferJson.Replace("\"compact\"", "\"bad-density\""), transferJson.Replace("\"Version\": 1", "\"Version\": 2") })
    {
        bool rejected = false; try { SettingsTransfer.Prepare(invalid, current); } catch (Exception ex) when (ex is InvalidDataException or JsonException) { rejected = true; }
        if (!rejected) throw new Exception("Invalid settings transfer accepted");
    }
    string? oldDir = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR"); string temporaryDir = Path.Combine(Path.GetTempPath(), "ha-transfer-" + Guid.NewGuid().ToString("N"));
    try
    {
        Directory.CreateDirectory(temporaryDir); Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", temporaryDir);
        HorizonArchive.AppSettings.Save(current); string? backup = HorizonArchive.AppSettings.BackupAndSave(imported);
        if (backup is null || !File.Exists(backup) || !File.ReadAllText(backup).Contains("D:\\\\LocalGame") || HorizonArchive.AppSettings.Read().Density != "compact") throw new Exception("Settings import backup");
    }
    finally { Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", oldDir); if (Directory.Exists(temporaryDir)) Directory.Delete(temporaryDir, true); }
    Console.WriteLine("Settings exchange, local path and unknown-field preservation: OK"); return 0;
}

if (args.Contains("--theme-shared-background-test"))
{
    string sharedId = Guid.NewGuid().ToString(), themeId = Guid.NewGuid().ToString();
    var settings = new HorizonArchive.AppSettings.Settings { BackgroundId = sharedId,
        Background = new() { Scale = 1.5, DimColor = "#123456", PanelOpacity = .6 },
        CarPreview = new() { Mode = "custom", Color = "#abcdef" }, PartPreview = new() { Mode = "dark", Color = "#ffffff" } };
    var first = new UserThemeStore.Theme { Id = Guid.NewGuid().ToString(), Name = "First", BasePreset = "horizon", Appearance = new(SolidColor: "#fedcba", CarPreviewMode: "white", CarPreviewColor: "#ffffff") };
    var second = new UserThemeStore.Theme { Id = Guid.NewGuid().ToString(), Name = "Second", BasePreset = "horizon", BackgroundId = themeId };
    ThemeBackgroundState.Apply(settings, first);
    if (settings.SharedThemeBackground?.BackgroundId != sharedId || settings.SolidBackgroundColor != "#fedcba" || settings.CarPreview.Mode != "white") throw new Exception("Shared background not captured");
    ThemeBackgroundState.Apply(settings, second);
    if (settings.BackgroundId != themeId || settings.CarPreview.Color != "#abcdef" || settings.SharedThemeBackground?.Background.Scale != 1.5) throw new Exception("Shared background lost across themes");
    string exported = SettingsTransfer.Export(settings);
    settings = SettingsTransfer.Prepare(exported, new HorizonArchive.AppSettings.Settings());
    if (settings.SharedThemeBackground?.Background.DimColor != "#123456") throw new Exception("Shared background not in exported settings");
    settings.ThemeBackgroundMode = "default"; ThemeBackgroundState.Apply(settings, second);
    if (settings.BackgroundId is not null || settings.SolidBackgroundColor is not null || settings.CarPreview.Mode != "white" || settings.SharedThemeBackground?.BackgroundId != sharedId) throw new Exception("Default appearance lost shared background");
    ThemeBackgroundState.Apply(settings, first);
    if (settings.BackgroundId is not null || settings.SharedThemeBackground?.BackgroundId != sharedId) throw new Exception("Default appearance changed when theme changed");
    settings = SettingsTransfer.Prepare(SettingsTransfer.Export(settings), new HorizonArchive.AppSettings.Settings());
    if (settings.ThemeBackgroundMode != "default" || settings.SharedThemeBackground?.BackgroundId != sharedId) throw new Exception("Mode or shared background did not survive exchange");
    settings.ThemeBackgroundMode = "shared"; ThemeBackgroundState.Apply(settings, first);
    if (settings.BackgroundId != sharedId || settings.SharedThemeBackground is not null || settings.CarPreview.Color != "#abcdef") throw new Exception("Shared mode did not restore background");
    ThemeBackgroundState.Apply(settings, second);
    if (settings.BackgroundId != sharedId) throw new Exception("Theme replaced shared mode background");
    settings.ThemeBackgroundMode = "theme"; ThemeBackgroundState.Apply(settings, first);
    if (settings.SolidBackgroundColor != "#fedcba" || settings.SharedThemeBackground?.BackgroundId != sharedId) throw new Exception("Theme mode did not restore theme background");
    ThemeBackgroundState.Apply(settings, null);
    if (settings.SharedThemeBackground is not null || settings.BackgroundId != sharedId || settings.Background.Scale != 1.5 || settings.Background.PanelOpacity != .6 || settings.CarPreview.Color != "#abcdef" || settings.PartPreview.Mode != "dark") throw new Exception("Shared background not restored");
    Console.WriteLine("Theme background: capture, multiple themes, settings exchange and restoration passed."); return 0;
}

if (args.Contains("--startup-registration-test"))
{
    var store = new FakeStartupStore();
    const string first = @"C:\Apps\Horizon Archive\HorizonArchive.exe", second = @"D:\New Build\HorizonArchive.exe";
    if (StartupRegistration.Inspect(store, first).Registered) throw new Exception("Unexpected startup entry");
    var registered = StartupRegistration.Set(store, first, true);
    if (!registered.Registered || !registered.Current || (string?)store.Value != '"' + first + '"') throw new Exception("Startup registration failed");
    if (StartupRegistration.Inspect(store, second).Current) throw new Exception("Different build not detected");
    if (!StartupRegistration.Set(store, second, true).Current) throw new Exception("Could not change startup build");
    store.FailWrites = true;
    try { StartupRegistration.Set(store, second, false); throw new Exception("Write failure ignored"); } catch (IOException) { }
    store.FailWrites = false;
    if (!StartupRegistration.Set(store, second, false).Available || store.Value is not null) throw new Exception("Startup removal failed");
    store.Value = "cmd.exe /c unrelated";
    if (!StartupRegistration.Inspect(store, second).Conflict) throw new Exception("Foreign command not detected");
    try { StartupRegistration.Set(store, second, false); throw new Exception("Foreign command accepted"); } catch (InvalidDataException) { }
    if ((string)store.Value != "cmd.exe /c unrelated") throw new Exception("Foreign command changed");
    string root = Path.Combine(Path.GetTempPath(), "ha-startup-launcher-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(root, "app"));
    try
    {
        string launcher = Path.Combine(root, "HorizonArchive.exe"), inner = Path.Combine(root, "app", "HorizonArchive.exe");
        File.WriteAllBytes(launcher, []); File.WriteAllBytes(inner, []);
        store.Value = '"' + inner + '"';
        if (!StartupRegistration.Inspect(store, inner).Current) throw new Exception("Legacy app entry should still be current");
        if (!StartupRegistration.Set(store, inner, true).Current || (string?)store.Value != '"' + launcher + '"') throw new Exception("Launcher not selected for startup");
        File.Delete(launcher);
        if (!StartupRegistration.Set(store, inner, true).Current || (string?)store.Value != '"' + inner + '"') throw new Exception("Direct build fallback failed");
    }
    finally { Directory.Delete(root, recursive: true); }
    Console.WriteLine("Startup registration: enable, build change, failure, disable and foreign command passed with in-memory store; Windows registry unchanged."); return 0;
}

if (args.Contains("--theme-json-test"))
{
    var source = new UserThemeStore.Theme { Id = Guid.NewGuid().ToString(), Name = "Тест", BasePreset = "horizon", Overrides = new() { ["base.bg"] = "#123456", ["base.text"] = "@base.bg" } };
    var text = ThemeColorsJson.Export(source); var loaded = ThemeColorsJson.Import(text);
    if (loaded.Name != source.Name || loaded.Id == source.Id || loaded.Overrides["base.text"] != "@base.bg" || loaded.BackgroundId is not null) throw new Exception("Theme JSON roundtrip");
    foreach (string invalid in new[] { text.Replace("HorizonArchiveColors", "Other"), text.Replace("#123456", "url(x)"), text.Replace("\"version\": 1", "\"version\": 2"), text.Replace("\"name\":", "\"script\": \"evil\", \"name\":") })
    {
        bool rejected = false; try { ThemeColorsJson.Import(invalid); } catch (Exception ex) when (ex is InvalidDataException or JsonException) { rejected = true; }
        if (!rejected) throw new Exception("Invalid JSON accepted");
    }
    Console.WriteLine("Color JSON roundtrip and invalid documents: OK"); return 0;
}

if (args.Contains("--still-frame-test"))
{
    int index = Array.IndexOf(args, "--still-frame-test");
    if (args.Length < index + 3) throw new ArgumentException("Supply GIF and WebP files.");
    foreach (string path in args.Skip(index + 1))
    {
        byte[] png = BackgroundStillFrame.Decode(path);
        if (!ThemePackage.MediaHeaderMatches("background.png", png)) throw new Exception("Still frame is not PNG: " + path);
    }
    Console.WriteLine("GIF and WebP still frames: OK"); return 0;
}

if (args.Contains("--theme-media-transfer-test"))
{
    string? oldDir = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
    string testDir = Path.Combine(Path.GetTempPath(), "ha-theme-media-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(testDir);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", testDir);
    try
    {
        byte[] preview = [137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82,0,0,0,1,0,0,0,1,8,6,0,0,0,0,0,0,0];
        byte[] gif = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
        var source = new ThemePackage.Package(new("HorizonArchiveTheme", 1, "Media", "horizon"), new(), new(Dim: .4, VideoSpeed: 1.5, PanelOpacity: .45, CardOpacity: .65, TableOpacity: .9, NavigationOpacity: .95, DialogOpacity: 1, SurfaceBlur: 8, BackgroundScale: 1.5, DimColor: "#123456"), preview, "media/background.gif", gif);
        try { ThemePackageTransfer.Install(source, _ => throw new IOException("Simulated save failure")); throw new Exception("Save failure ignored"); } catch (IOException) { }
        if (BackgroundLibrary.Read().Items.Count != 0 || UserThemeStore.Read().Themes.Count != 0) throw new Exception("Import rollback failed");
        var installed = ThemePackageTransfer.Install(source); var theme = installed.Themes.Single();
        if (theme.BackgroundId is null || theme.Appearance?.Dim != .4 || !File.ReadAllBytes(BackgroundLibrary.AssetPath(BackgroundLibrary.Find(theme.BackgroundId)!)).SequenceEqual(gif)) throw new Exception("Installed media or settings missing");
        var options = ThemePackageTransfer.ToBackgroundOptions(theme.Appearance!);
        if (options.Dim != .4 || options.Scale != 1.5 || options.DimColor != "#123456" || options.VideoSpeed != 1.5 || options.SurfaceBlur != 8 || options.PanelOpacity != .45 || options.CardOpacity != .65 || options.TableOpacity != .9 || options.NavigationOpacity != .95 || options.DialogOpacity != 1 || !options.VideoLoop || !HorizonArchive.AppSettings.IsBackgroundValid(options)) throw new Exception("Theme appearance mapping failed");
        if (HorizonArchive.AppSettings.IsBackgroundValid(new() { Scale = 3.01 }) || HorizonArchive.AppSettings.IsBackgroundValid(new() { DimColor = "url(x)" })) throw new Exception("Invalid background display setting accepted");
        options.VideoLoop = false; options.VideoMuted = false; options.VideoVolume = .65; options.VideoPauseUnfocused = true;
        var savedAppearance = ThemePackageTransfer.FromBackgroundOptions(options, new() { Mode = "custom", Color = "#123456" }, new() { Mode = "transparent", Color = "#ffffff" });
        var restoredOptions = ThemePackageTransfer.ToBackgroundOptions(savedAppearance);
        if (restoredOptions.VideoLoop || restoredOptions.VideoMuted || restoredOptions.VideoVolume != .65 || !restoredOptions.VideoPauseUnfocused || restoredOptions.Dim != .4 || savedAppearance.CarPreviewColor != "#123456" || savedAppearance.PartPreviewMode != "transparent") throw new Exception("Current background snapshot roundtrip failed");
        var exported = ThemePackage.Import(ThemePackage.Export(ThemePackageTransfer.Export(theme, preview)));
        if (exported.Appearance != source.Appearance || !exported.Background!.SequenceEqual(gif)) throw new Exception("Media transfer roundtrip failed");
        UserThemeStore.Delete(theme.Id); BackgroundLibrary.Remove(theme.BackgroundId, null);
        Console.WriteLine("Theme media install, rollback and export: OK");
    }
    finally
    {
        Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", oldDir);
        foreach (var file in Directory.GetFiles(testDir)) File.Delete(file);
        string assets = Path.Combine(testDir, "background-assets"); if (Directory.Exists(assets)) Directory.Delete(assets); Directory.Delete(testDir);
    }
    return 0;
}

if (args.Contains("--media-range-test"))
{
    static void Check(string? h, long size, MediaByteRange.Kind kind, long start, long count)
    {
        var result = MediaByteRange.Parse(h, size);
        if (result != new MediaByteRange.Result(kind, start, count)) throw new Exception($"Unexpected range for {h}: {result}");
    }
    Check(null, 100, MediaByteRange.Kind.Full, 0, 100);
    Check("bytes=0-9", 100, MediaByteRange.Kind.Partial, 0, 10);
    Check("bytes=90-", 100, MediaByteRange.Kind.Partial, 90, 10);
    Check("bytes=-10", 100, MediaByteRange.Kind.Partial, 90, 10);
    Check("bytes=-200", 100, MediaByteRange.Kind.Partial, 0, 100);
    Check("bytes=90-200", 100, MediaByteRange.Kind.Partial, 90, 10);
    Check("bytes=100-", 100, MediaByteRange.Kind.Unsatisfiable, 0, 0);
    Check("bytes=-0", 100, MediaByteRange.Kind.Unsatisfiable, 0, 0);
    Check("bytes=0-0", 0, MediaByteRange.Kind.Unsatisfiable, 0, 0);
    Check("bytes=5-3", 100, MediaByteRange.Kind.Unsatisfiable, 0, 0);
    Check("bytes=0-1,4-5", 100, MediaByteRange.Kind.Full, 0, 100);
    Check("bytes=bad", 100, MediaByteRange.Kind.Full, 0, 100);
    using (var segment = new MediaSegmentStream(new MemoryStream(Enumerable.Range(0, 100).Select(x => (byte)x).ToArray()), 10, 5))
    {
        var buffer = new byte[20];
        if (segment.Read(buffer, 0, buffer.Length) != 5 || !buffer.Take(5).SequenceEqual(new byte[] {10,11,12,13,14}) || segment.Read(buffer, 0, 1) != 0) throw new Exception("Media segment bounds");
        segment.Seek(-2, SeekOrigin.End);
        if (segment.ReadAsync(buffer.AsMemory(0, 4)).AsTask().GetAwaiter().GetResult() != 2 || buffer[0] != 13 || buffer[1] != 14) throw new Exception("Media segment seek or async read");
        try { segment.Seek(1, SeekOrigin.End); throw new Exception("Out of bounds seek accepted"); } catch (IOException) { }
    }
    Console.WriteLine("Media byte ranges and bounded stream: OK"); return 0;
}

if (args.Contains("--language-template-test"))
{
    byte[] template = LocalizationCatalog.EnglishTemplate();
    using var parsed = JsonDocument.Parse(template);
    if (!parsed.RootElement.TryGetProperty("settings.title", out var title) || title.GetString() != "Settings" || !parsed.RootElement.TryGetProperty("common.carCount", out _)) throw new Exception("Invalid English language template");
    var parts = new[] {
        new GarageMetadata.Upgrade("Brakes", 1, 3, "Тормоза", "", null, NameEnglish: "Race brakes", CategoryEnglish: "Platform", NameKey: "_&123", CategoryKey: "_&456"),
        new GarageMetadata.Upgrade("Brakes", 2, 3, "Тормоза", "", null, NameEnglish: "Race brakes", NameKey: "_&123"),
        new GarageMetadata.Upgrade("Brakes", 3, 3, "Тормоза", "", null, NameEnglish: "First", NameKey: "_&789"),
        new GarageMetadata.Upgrade("Brakes", 4, 3, "Тормоза", "", null, NameEnglish: "Other", NameKey: "_&789"),
        new GarageMetadata.Upgrade("Brakes", 5, 3, "Тормоза", "", null, NameEnglish: "Invalid", NameKey: "_&not-a-number") };
    string templateBefore = JsonSerializer.Serialize(parts); byte[] extended = LanguageTemplate.Build(parts); using var doc = JsonDocument.Parse(extended);
    if (doc.RootElement.GetProperty("upgrade.name.123").GetString() != "Race brakes" || doc.RootElement.GetProperty("upgrade.category.456").GetString() != "Platform" || doc.RootElement.TryGetProperty("upgrade.name.789", out _) || doc.RootElement.TryGetProperty("upgrade.name.not-a-number", out _) || templateBefore != JsonSerializer.Serialize(parts) || !LocalizationCatalog.IsUsableUserCatalog("de", System.Text.Encoding.UTF8.GetString(extended))) throw new Exception("Upgrade translation template failed");
    var large = Enumerable.Range(1, 300).Select(i => new GarageMetadata.Upgrade("Brakes", i, 3, "", "", null, NameEnglish: new string('A', 10000), NameKey: "_&" + i)).ToArray();
    byte[] bounded = LanguageTemplate.Build(large); if (bounded.Length > 2 * 1024 * 1024 || !LocalizationCatalog.IsUsableUserCatalog("de", System.Text.Encoding.UTF8.GetString(bounded))) throw new Exception("Oversized language template");
    Console.WriteLine("Embedded language template: OK"); return 0;
}

if (args.Contains("--background-library-test"))
{
    string? oldDir = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
    string testDir = Path.Combine(Path.GetTempPath(), "ha-background-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(testDir);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", testDir);
    string source = Path.Combine(testDir, "source.png"), fake = Path.Combine(testDir, "fake.jpg"), index = Path.Combine(testDir, "backgrounds.json");
    byte[] image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/aWQAAAAASUVORK5CYII=");
    try
    {
        File.WriteAllBytes(source, image); var item = BackgroundLibrary.Import(source); string stored = BackgroundLibrary.AssetPath(item);
        var measured = BackgroundLibrary.Measure(); if (measured.Bytes != image.Length || measured.Count != 1 || measured.Missing != 0) throw new Exception("Background library size");
        if (!File.ReadAllBytes(source).SequenceEqual(image) || !File.ReadAllBytes(stored).SequenceEqual(image) || BackgroundLibrary.Read().Items.Count != 1 || BackgroundLibrary.Find(item.Id)?.Id != item.Id || BackgroundLibrary.Find("../escape") is not null) throw new Exception("Background copy or identifier lookup");
        File.Delete(source); if (!File.ReadAllBytes(stored).SequenceEqual(image)) throw new Exception("Missing original affected managed copy");
        File.WriteAllBytes(fake, image); string existing = File.ReadAllText(index);
        try { BackgroundLibrary.Import(fake); throw new Exception("Mismatched image accepted"); } catch (InvalidDataException) { }
        if (File.ReadAllText(index) != existing || Directory.GetFiles(BackgroundLibrary.AssetsDirectory).Length != 1) throw new Exception("Failed import changed library");
        string gifSource = Path.Combine(testDir, "animation.gif");
        byte[] gif = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
        File.WriteAllBytes(gifSource, gif); var gifItem = BackgroundLibrary.Import(gifSource);
        string gifStored = BackgroundLibrary.AssetPath(gifItem);
        if (gifItem.Extension != ".gif" || !File.ReadAllBytes(gifStored).SequenceEqual(gif) || BackgroundLibrary.Find(gifItem.Id)?.Id != gifItem.Id) throw new Exception("GIF import failed");
        try { BackgroundLibrary.Remove(gifItem.Id, gifItem.Id); throw new Exception("Active background removed"); } catch (InvalidDataException) { }
        if (!File.Exists(gifStored)) throw new Exception("Active background copy lost");
        try { BackgroundLibrary.Remove(gifItem.Id, item.Id, _ => throw new IOException("Simulated delete failure")); throw new Exception("Delete failure ignored"); } catch (IOException) { }
        if (!File.ReadAllBytes(gifStored).SequenceEqual(gif) || BackgroundLibrary.Find(gifItem.Id) is null || !File.Exists(gifSource)) throw new Exception("Delete failure did not restore library");
        BackgroundLibrary.Remove(gifItem.Id, item.Id);
        if (File.Exists(gifStored) || !File.Exists(gifSource) || BackgroundLibrary.Find(gifItem.Id) is not null) throw new Exception("GIF removal or original preservation failed");
        File.Delete(gifSource);
        string videoSource = Path.Combine(testDir, "sample.mp4");
        byte[] videoHeader = [0, 0, 0, 12, 102, 116, 121, 112, 105, 115, 111, 109];
        File.WriteAllBytes(videoSource, videoHeader); var videoItem = BackgroundLibrary.Import(videoSource);
        if (!File.ReadAllBytes(BackgroundLibrary.AssetPath(videoItem)).SequenceEqual(videoHeader)) throw new Exception("Video import failed");
        BackgroundLibrary.Remove(videoItem.Id, item.Id); File.Delete(videoSource);
        string beforeBytes = File.ReadAllText(index);
        try { BackgroundLibrary.ImportBytes("../escape.mp4", videoHeader); throw new Exception("Unsafe name accepted"); } catch (InvalidDataException) { }
        try { BackgroundLibrary.ImportBytes("sample.gif", videoHeader); throw new Exception("Invalid media accepted"); } catch (InvalidDataException) { }
        if (File.ReadAllText(index) != beforeBytes) throw new Exception("Rejected media modified library");
        var archiveItem = BackgroundLibrary.ImportBytes("background.mp4", videoHeader);
        if (!File.ReadAllBytes(BackgroundLibrary.AssetPath(archiveItem)).SequenceEqual(videoHeader)) throw new Exception("Archive media import failed");
        BackgroundLibrary.Remove(archiveItem.Id, item.Id);
        string largeSource = Path.Combine(testDir, "large.gif");
        byte[] large = new byte[200_000]; gif.CopyTo(large, 0); for (int i = gif.Length; i < large.Length; i++) large[i] = (byte)(i % 251);
        File.WriteAllBytes(largeSource, large); var largeItem = BackgroundLibrary.Import(largeSource);
        if (!File.ReadAllBytes(largeSource).SequenceEqual(large) || !File.ReadAllBytes(BackgroundLibrary.AssetPath(largeItem)).SequenceEqual(large)) throw new Exception("Streamed copy failed");
        BackgroundLibrary.Remove(largeItem.Id, item.Id); File.Delete(largeSource);
        File.Delete(stored); measured = BackgroundLibrary.Measure(); if (measured.Count != 1 || measured.Missing != 1 || measured.Bytes != 0) throw new Exception("Missing asset measurement"); File.WriteAllBytes(stored, image);
        File.WriteAllText(index, "{broken"); string corrupt = File.ReadAllText(index);
        try { BackgroundLibrary.Import(fake); throw new Exception("Corrupt index accepted"); } catch (JsonException) { }
        if (File.ReadAllText(index) != corrupt || !File.Exists(stored)) throw new Exception("Corrupt index changed");
        File.Delete(stored); Console.WriteLine("Background managed copy, missing original, format mismatch and corruption protection: OK");
    }
    finally
    {
        Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", oldDir);
        if (File.Exists(source)) File.Delete(source); if (File.Exists(fake)) File.Delete(fake); if (File.Exists(index)) File.Delete(index);
        string assets = Path.Combine(testDir, "background-assets"); if (Directory.Exists(assets)) Directory.Delete(assets); Directory.Delete(testDir);
    }
    return 0;
}

if (args.Contains("--user-theme-store-test"))
{
    string? oldDir = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
    string testDir = Path.Combine(Path.GetTempPath(), "ha-theme-store-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(testDir);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", testDir);
    string file = Path.Combine(testDir, "custom-themes.json");
    try
    {
        var library = UserThemeStore.Read(); var id = Guid.NewGuid().ToString();
        string mediaId = Guid.NewGuid().ToString();
        library.Themes.Add(new UserThemeStore.Theme { Id = id, Name = "My theme", BasePreset = "midnight", BackgroundId = mediaId, Appearance = new(VideoSpeed: 1.5), Overrides = new() { ["base.accent"] = "#12345678", ["future.token"] = "#fff" } });
        UserThemeStore.Save(library); var round = UserThemeStore.Read();
        if (round.Themes.Count != 1 || round.Themes[0].Id != id || round.Themes[0].BackgroundId != mediaId || round.Themes[0].Appearance?.VideoSpeed != 1.5 || round.Themes[0].Overrides["future.token"] != "#fff") throw new Exception("Theme roundtrip");
        round.Themes[0].Name = "Renamed"; UserThemeStore.Save(round);
        if (UserThemeStore.Read().Themes[0].Name != "Renamed") throw new Exception("Theme update");
        round.Extra = new() { ["FutureField"] = JsonDocument.Parse("{\"keep\":true}").RootElement.Clone() };
        UserThemeStore.Save(round);
        if (UserThemeStore.Read().Extra?["FutureField"].GetProperty("keep").GetBoolean() != true) throw new Exception("Future field lost");
        round.Themes.Add(new UserThemeStore.Theme { Id = id, Name = "Duplicate" });
        try { UserThemeStore.Save(round); throw new Exception("Duplicate id accepted"); } catch (InvalidDataException) { }
        round.Themes.RemoveAt(1);
        round.Themes[0].Overrides["base.bg"] = "@base.panel"; round.Themes[0].Overrides["base.panel"] = "@base.bg";
        try { UserThemeStore.Save(round); throw new Exception("Cyclic palette accepted"); } catch (InvalidDataException) { }
        round.Themes[0].Overrides.Remove("base.bg"); round.Themes[0].Overrides.Remove("base.panel");
        string existing = File.ReadAllText(file); round.Themes[0].Overrides["base.bg"] = "url(file:///secret)";
        try { UserThemeStore.Save(round); throw new Exception("Unsafe value accepted"); } catch (InvalidDataException) { }
        if (File.ReadAllText(file) != existing) throw new Exception("Rejected value changed file");
        var updated = UserThemeStore.Read().Themes[0]; updated.Id = id.ToUpperInvariant(); updated.Name = "Via upsert";
        updated.Extra = new() { ["FutureThemeField"] = JsonDocument.Parse("123").RootElement.Clone() };
        // Existing extra fields take precedence over a frontend payload.
        var inserted = UserThemeStore.Upsert(updated);
        if (inserted.Themes.Count != 1 || inserted.Themes[0].Name != "Via upsert") throw new Exception("Upsert by GUID");
        var oldEditorPayload = new UserThemeStore.Theme { Id = id, Name = "Old editor", BasePreset = "midnight", Overrides = new() };
        var kept = UserThemeStore.Upsert(oldEditorPayload).Themes[0];
        if (kept.BackgroundId != mediaId || kept.Appearance?.VideoSpeed != 1.5) throw new Exception("Old editor erased theme media");
        string beforeMissingDelete = File.ReadAllText(file);
        try { UserThemeStore.Delete(Guid.NewGuid().ToString()); throw new Exception("Missing theme deleted"); } catch (InvalidDataException) { }
        if (File.ReadAllText(file) != beforeMissingDelete) throw new Exception("Missing delete changed file");
        if (UserThemeStore.Delete(id).Themes.Count != 0) throw new Exception("Theme delete");
        UserThemeStore.Upsert(updated);
        File.WriteAllText(file, "{broken"); string corrupt = File.ReadAllText(file);
        try { UserThemeStore.Save(new UserThemeStore.Library()); throw new Exception("Broken file overwritten"); } catch (JsonException) { }
        if (File.ReadAllText(file) != corrupt) throw new Exception("Broken file changed");
        File.WriteAllText(file, "{\"Version\":999,\"Themes\":[]}"); string future = File.ReadAllText(file);
        try { UserThemeStore.Save(new UserThemeStore.Library()); throw new Exception("Future version overwritten"); } catch (InvalidDataException) { }
        if (File.ReadAllText(file) != future) throw new Exception("Future file changed");
        Console.WriteLine("Theme library roundtrip, edits, unknown token and corruption protection: OK");
    }
    finally { Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", oldDir); if (File.Exists(file)) File.Delete(file); Directory.Delete(testDir); }
    return 0;
}

if (args.Contains("--theme-package-test"))
{
    byte[] preview = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82, 0, 0, 0, 1, 0, 0, 0, 1, 8, 6, 0, 0, 0, 0, 0, 0, 0]; // header fixture; not a decoded image
    var original = new ThemePackage.Package(new("HorizonArchiveTheme", 1, "Test", "horizon"),
        new() { ["base.accent"] = "#12345678", ["button.primary"] = "@base.accent", ["button.hover"] = "#12ab34", ["future.token"] = "#fff" },
        new("cover", .8, .9, true, true, .3), preview, "media/background.gif", [71, 73, 70, 56, 57, 97]);
    var simple = original with { BackgroundName = null, Background = null, Appearance = new() };
    var importedTheme = ThemePackageTransfer.Import(ThemePackage.Import(ThemePackage.Export(simple)));
    if (importedTheme.Name != original.Metadata.Name || importedTheme.BasePreset != "horizon" || importedTheme.Overrides["future.token"] != "#fff" || !Guid.TryParse(importedTheme.Id, out _)) throw new Exception("Theme transfer");
    try { ThemePackageTransfer.Import(original); throw new Exception("Background silently discarded"); } catch (InvalidDataException) { }
    try { ThemePackageTransfer.Import(simple with { Appearance = new(Volume: .5) }); throw new Exception("Appearance silently discarded"); } catch (InvalidDataException) { }
    var decoded = ThemePackage.Import(ThemePackage.Export(original));
    if (decoded.Metadata != original.Metadata || decoded.Appearance != original.Appearance || decoded.Palette["future.token"] != "#fff" || decoded.Palette["button.hover"] != "#12ab34" || !decoded.Background!.SequenceEqual(original.Background!)) throw new Exception("Theme package roundtrip");
    var extended = original with { Appearance = new(PositionX: 12, PositionY: 87, Dim: .35, Blur: 8, Brightness: 125, Saturation: 80, VideoSpeed: 1.5, PauseUnfocused: true, CarPreviewMode: "custom", CarPreviewColor: "#123456", PartPreviewMode: "transparent", PartPreviewColor: "#ffffff") };
    if (ThemePackage.Import(ThemePackage.Export(extended)).Appearance != extended.Appearance) throw new Exception("Extended appearance roundtrip");
    var solid = simple with { Appearance = new(SolidColor: "#123456") };
    if (ThemePackage.Import(ThemePackage.Export(solid)).Appearance.SolidColor != "#123456") throw new Exception("Solid background roundtrip");
    using (var oldBytes = new MemoryStream())
    {
        using (var oldArchive = new ZipArchive(oldBytes, ZipArchiveMode.Create, true))
        using (var source = new ZipArchive(new MemoryStream(ThemePackage.Export(simple)), ZipArchiveMode.Read))
            foreach (var sourceEntry in source.Entries)
            {
                using var output = oldArchive.CreateEntry(sourceEntry.FullName).Open();
                if (sourceEntry.FullName == "appearance.json") output.Write(System.Text.Encoding.UTF8.GetBytes("{\"fit\":\"cover\",\"backgroundOpacity\":1,\"surfaceOpacity\":1,\"muted\":true,\"loop\":true,\"volume\":0}"));
                else { using var input = sourceEntry.Open(); input.CopyTo(output); }
            }
        if (ThemePackage.Import(oldBytes.ToArray()).Appearance != new ThemePackage.Appearance()) throw new Exception("Older appearance defaults");
    }
    static void Reject(Action action) { try { action(); } catch (InvalidDataException) { return; } throw new Exception("Invalid theme accepted"); }
    Reject(() => ThemePackage.Export(original with { Palette = new() { ["base.bg"] = "url(file:///secret)" } }));
    Reject(() => ThemePackage.Export(original with { Palette = new() { ["base.bg"] = "@base.panel", ["base.panel"] = "@base.bg" } }));
    Reject(() => ThemePackage.Export(original with { Metadata = original.Metadata with { Version = 2 } }));
    Reject(() => ThemePackage.Export(original with { Appearance = new(Volume: 2) }));
    Reject(() => ThemePackage.Export(original with { Appearance = new(SolidColor: "#123456") }));
    Reject(() => ThemePackage.Export(simple with { Appearance = new(SolidColor: "url(x)") }));
    Reject(() => ThemePackage.Export(original with { Appearance = new(VideoSpeed: 0) }));
    Reject(() => ThemePackage.Export(original with { Appearance = new(PositionX: 101) }));
    Reject(() => ThemePackage.Export(original with { Appearance = new(Blur: double.NaN) }));
    Reject(() => ThemePackage.Export(original with { Appearance = new(CarPreviewMode: "custom", CarPreviewColor: "url(x)") }));
    Reject(() => ThemePackage.Export(original with { Appearance = new(PartPreviewMode: "dark") }));
    Reject(() => ThemePackage.Export(original with { BackgroundName = "../escape.png" }));
    Reject(() => ThemePackage.Export(original with { BackgroundName = "media/background.mp4" }));
    Reject(() => ThemePackage.Export(original with { PreviewPng = preview[..8] }));
    var widePreview = (byte[])preview.Clone(); widePreview[18] = 0x20; widePreview[19] = 1;
    Reject(() => ThemePackage.Export(original with { PreviewPng = widePreview }));
    Reject(() => ThemePackage.Export(original with { Palette = new() { ["base.bg"] = "#fff\n" } }));
    foreach (var (name, header) in new (string, byte[])[] {
        ("media/background.png", preview), ("media/background.jpg", [0xff,0xd8,0xff]),
        ("media/background.webp", [82,73,70,70,0,0,0,0,87,69,66,80]),
        ("media/background.bmp", [66,77]), ("media/background.gif", [71,73,70,56,57,97]),
        ("media/background.mp4", [0,0,0,12,102,116,121,112,0,0,0,0]),
        ("media/background.webm", [0x1a,0x45,0xdf,0xa3]) })
    { var round = ThemePackage.Import(ThemePackage.Export(original with { BackgroundName = name, Background = header })); if (!round.Background!.SequenceEqual(header)) throw new Exception("Media header roundtrip " + name); }
    byte[] Alter(string entryName)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            foreach (string name in new[] { "manifest.json", "palette.json", "appearance.json", "preview.png", entryName })
            { using var stream = zip.CreateEntry(name).Open(); stream.Write(preview); }
        }
        return buffer.ToArray();
    }
    Reject(() => ThemePackage.Import(Alter("../escape.png")));
    Reject(() => ThemePackage.Import(Alter("manifest.json")));
    byte[] AlterValidTheme(string entryName, byte[] replacement, bool addEntry = false)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        using (var source = new ZipArchive(new MemoryStream(ThemePackage.Export(simple)), ZipArchiveMode.Read))
        {
            foreach (var entry in source.Entries)
            {
                using var output = zip.CreateEntry(entry.FullName).Open();
                if (!addEntry && entry.FullName == entryName) output.Write(replacement);
                else { using var input = entry.Open(); input.CopyTo(output); }
            }
            if (addEntry) { using var output = zip.CreateEntry(entryName).Open(); output.Write(replacement); }
        }
        return buffer.ToArray();
    }
    byte[] cssPayload = System.Text.Encoding.UTF8.GetBytes("{\"base.bg\":\"url(https://example.invalid/x)\"}");
    byte[] craftedCss = AlterValidTheme("palette.json", cssPayload);
    byte[] craftedScript = AlterValidTheme("script.js", System.Text.Encoding.UTF8.GetBytes("not executable"), addEntry: true);
    foreach (byte[] crafted in new[] { craftedCss, craftedScript })
    {
        Reject(() => ThemePackage.Import(crafted));
        Reject(() => { using var zip = new ZipArchive(new MemoryStream(crafted), ZipArchiveMode.Read); ThemePackageStreaming.Inspect(zip); });
    }
    Console.WriteLine("Theme package roundtrip, future tokens, validation, traversal and duplicate entry rejection: OK");
    return 0;
}

if (args.Contains("--language-import-test"))
{
    string root = Path.Combine(Path.GetTempPath(), "ha-language-import-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
    try
    {
        string source = Path.Combine(root, "de.json"), target = Path.Combine(root, "target"); Directory.CreateDirectory(target);
        File.WriteAllText(source, "{\"settings.title\":\"Einstellungen\"}");
        var candidate = LocalizationImport.Read(source); var installed = LocalizationImport.Install(target, candidate, false);
        if (installed.PreviousCopy is not null || !File.Exists(installed.Destination) || !File.Exists(source)) throw new Exception("Translation install failed");
        File.WriteAllText(source, "{\"settings.title\":\"Neu\"}"); var changed = LocalizationImport.Read(source);
        try { LocalizationImport.Install(target, changed, false); throw new Exception("Unconfirmed overwrite accepted"); } catch (IOException) { }
        if (!File.ReadAllText(installed.Destination).Contains("Einstellungen")) throw new Exception("Existing translation changed");
        var replaced = LocalizationImport.Install(target, changed, true);
        if (replaced.PreviousCopy is null || !File.ReadAllText(replaced.PreviousCopy).Contains("Einstellungen") || !File.ReadAllText(replaced.Destination).Contains("Neu")) throw new Exception("Translation backup or replacement failed");
        File.WriteAllBytes(source, new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes("{\"settings.title\":\"BOM\"}")).ToArray());
        if (!LocalizationImport.Read(source).Content.Contains("BOM")) throw new Exception("UTF-8 BOM rejected");
        File.WriteAllText(source, "{broken"); try { LocalizationImport.Read(source); throw new Exception("Invalid JSON accepted"); } catch (InvalidDataException) { }
        if (!File.ReadAllText(replaced.Destination).Contains("Neu")) throw new Exception("Invalid input changed translation");
        File.WriteAllBytes(source, new byte[] { 0xff, 0xfe, 0xff }); try { LocalizationImport.Read(source); throw new Exception("Invalid encoding accepted"); } catch (InvalidDataException) { }
        File.WriteAllBytes(source, System.Text.Encoding.Unicode.GetPreamble().Concat(System.Text.Encoding.Unicode.GetBytes("{\"settings.title\":\"Alt\"}")).ToArray()); try { LocalizationImport.Read(source); throw new Exception("UTF-16 accepted"); } catch (InvalidDataException) { }
        Console.WriteLine("Language import: UTF-8 validation, partial translation, overwrite protection and backup passed."); return 0;
    }
    finally
    {
        string tempBase = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(root).StartsWith(tempBase, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(root).StartsWith("ha-language-import-", StringComparison.Ordinal)) throw new InvalidOperationException("Unsafe temporary path.");
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

if (args.Contains("--external-language-settings-test"))
{
    string? oldDir = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
    string testDir = Path.Combine(Path.GetTempPath(), "ha-language-test-" + Guid.NewGuid().ToString("N"));
    string localeDir = Path.Combine(testDir, "locales"); Directory.CreateDirectory(localeDir);
    string localeFile = Path.Combine(localeDir, "de.json");
    try
    {
        File.WriteAllText(localeFile, "{\"settings.title\":\"Einstellungen\"}");
        Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", testDir);
        if (HorizonArchive.AppSettings.WebProfileDirectory != Path.Combine(testDir, "web-app")) throw new Exception("WebView profile not isolated with data directory");
        if (!HorizonArchive.AppSettings.IsLanguageAvailable("de")) throw new Exception("Custom locale not found");
        var settings = HorizonArchive.AppSettings.Read(); settings.Language = "de"; HorizonArchive.AppSettings.Save(settings);
        if (HorizonArchive.AppSettings.Read().Language != "de" || LocalizationCatalog.Instance.Text("settings.title", "de") != "Einstellungen") throw new Exception("Custom locale persistence");
        if (LocalizationCatalog.Instance.Text("settings.close", "de") != LocalizationCatalog.Instance.Text("settings.close", "en")) throw new Exception("Custom locale fallback");
        settings.Language = "xx-missing";
        try { HorizonArchive.AppSettings.Save(settings); throw new Exception("Unknown locale accepted"); } catch (InvalidDataException) { }
        if (HorizonArchive.AppSettings.Read().Language != "de") throw new Exception("Rejected value changed settings");
        Console.WriteLine("External language selection, persistence, fallback and rejection: OK");
    }
    finally
    {
        Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", oldDir);
        if (File.Exists(Path.Combine(testDir, "settings.json"))) File.Delete(Path.Combine(testDir, "settings.json"));
        File.Delete(localeFile); Directory.Delete(localeDir); Directory.Delete(testDir);
    }
    return 0;
}

if (args.Contains("--i18n-test"))
{
    var localeTestCatalog = LocalizationCatalog.Instance;
    if (localeTestCatalog.Text("settings.title", "ru") != "Настройки" || localeTestCatalog.Text("settings.title", "en") != "Settings") throw new Exception("Embedded resources");
    foreach (var (n, expected) in new[] { (0, "0 машин"), (1, "1 машина"), (2, "2 машины"), (5, "5 машин"), (11, "11 машин"), (21, "21 машина") })
        if (localeTestCatalog.Text("common.carCount", "ru", count: n) != expected) throw new Exception("Russian plural " + n);
    if (localeTestCatalog.Text("common.carCount", "en", count: -1) != "-1 car" || localeTestCatalog.Text("common.carCount", "en", count: 2) != "2 cars") throw new Exception("English plural");
    const string pluralFixture = "{\"form\":{\"zero\":\"zero\",\"one\":\"one\",\"two\":\"two\",\"few\":\"few\",\"many\":\"many\",\"other\":\"other\"}}";
    var multilingual = LocalizationCatalog.FromJson(pluralFixture, pluralFixture);
    foreach (var language in new[] { "de-DE", "fr", "pl", "ar", "ja", "pt-PT" })
        ((Dictionary<string, Dictionary<string, JsonElement>>)multilingual.Catalogs)[language] = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(pluralFixture)!;
    foreach (var (language, n, expected) in new[] { ("de-DE", 1m, "one"), ("de-DE", 2m, "other"), ("fr", 0m, "one"), ("pl", 2m, "few"), ("pl", 5m, "many"), ("ar", 0m, "zero"), ("ar", 2m, "two"), ("ar", 11m, "many"), ("ja", 1m, "other"), ("pt-PT", 0m, "other"), ("pt-PT", 1.0m, "one"), ("ru", 1.5m, "other"), ("ru", 1.0001m, "one") })
        if (multilingual.Text("form", language, count: n) != expected) throw new Exception($"CLDR plural: {language} {n} expected {expected}");
    if (localeTestCatalog.Text("common.carCount", "ru", new Dictionary<string, object?> { ["count"] = 2 }) != "2 машины" ||
        localeTestCatalog.Text("common.carCount", "en", new Dictionary<string, object?> { ["count"] = 1L }) != "1 car" ||
        localeTestCatalog.Text("common.carCount", "en", new Dictionary<string, object?> { ["count"] = 7 }, count: 2) != "2 cars")
        throw new Exception("Native count argument plural selection or explicit override");
    if (localeTestCatalog.Text("common.numberExample", "ru", new Dictionary<string, object?> { ["value"] = 1.5m }) != "Значение: 1,5") throw new Exception("Russian number");
    var fallback = LocalizationCatalog.FromJson("{\"only\":\"Hello {name}\"}", "{}");
    if (fallback.Text("only", "ru", new Dictionary<string, object?> { ["name"] = "A" }) != "Hello A" || fallback.Text("missing", "ru") != "missing") throw new Exception("Fallback");
    if (!localeTestCatalog.Catalogs["en"].Keys.ToHashSet().SetEquals(localeTestCatalog.Catalogs["ru"].Keys)) throw new Exception("Current catalogue key parity");
    string localeFixtureDir = Path.Combine(Path.GetTempPath(), "ha-locales-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(localeFixtureDir);
    try
    {
        File.WriteAllText(Path.Combine(localeFixtureDir, "de.json"), "{\"settings.title\":\"Einstellungen\",\"constructor\":\"ignored\",\"test.count\":{\"one\":\"{count} Auto\",\"other\":\"{count} Autos\"}}");
        File.WriteAllText(Path.Combine(localeFixtureDir, "ru.json"), "{\"settings.title\":\"Тест\"}");
        File.WriteAllText(Path.Combine(localeFixtureDir, "fr.json"), "{broken");
        var externalTest = LocalizationCatalog.FromJson("{\"settings.title\":\"Settings\",\"fallback\":\"English\"}", "{\"settings.title\":\"Настройки\",\"fallback\":\"Русский\"}");
        externalTest.LoadUserCatalogs(localeFixtureDir);
        if (externalTest.Text("settings.title", "de") != "Einstellungen" || externalTest.Text("fallback", "de") != "English" || externalTest.Text("fallback", "ru") != "Русский" || externalTest.Text("settings.title", "ru") != "Тест" || externalTest.Catalogs.ContainsKey("fr") || externalTest.Catalogs["de"].ContainsKey("constructor")) throw new Exception("External catalogue merge or validation");
        if (externalTest.Text("test.count", "de", new Dictionary<string, object?> { ["count"] = 1 }) != "1 Auto" || externalTest.Text("test.count", "de", new Dictionary<string, object?> { ["count"] = 2 }) != "2 Autos") throw new Exception("External native plural selection");
        Console.WriteLine("External locale loading, overrides, validation and fallback: OK");
    }
    finally
    {
        foreach (string file in Directory.GetFiles(localeFixtureDir)) File.Delete(file);
        Directory.Delete(localeFixtureDir);
    }
    NativeLocalization.Language = "en";
    string nativeConfirmation = NativeLocalization.Text("native.backupConfirm", ("garage", 5), ("owned", 2));
    if (!nativeConfirmation.Contains("Instances in backup: 5") || !nativeConfirmation.Contains("manual marks: 2") || NativeLocalization.Text("native.cancel") != "Cancel") throw new Exception("Native English messages");
    NativeLocalization.Language = "ru";
    if (!NativeLocalization.Text("native.backupConfirm", ("garage", 5), ("owned", 2)).Contains("Экземпляров в копии: 5") || NativeLocalization.Text("native.cancel") != "Отмена") throw new Exception("Native Russian messages");
    foreach (var language in new[] { "ru", "en" })
    {
        NativeLocalization.Language = language;
        try { StateStore.ImportBackup("null"); throw new Exception("Empty backup accepted"); }
        catch (InvalidDataException ex) { if (ex.Message != NativeLocalization.Text("error.backupEmpty")) throw; }
        try { StateStore.ImportBackup("{}"); throw new Exception("Invalid backup accepted"); }
        catch (InvalidDataException ex) { if (ex.Message != NativeLocalization.Text("error.backupFormat")) throw; }
        try { HorizonArchive.AppSettings.Save(new HorizonArchive.AppSettings.Settings { ZoomFactor = 0 }); throw new Exception("Invalid settings accepted"); }
        catch (InvalidDataException ex) { if (ex.Message != NativeLocalization.Text("error.settingsInvalid")) throw; }
    }
    NativeLocalization.Language = "ru";
    Console.WriteLine("Invalid settings and backup messages in both languages: OK");
    Console.WriteLine("Native dialog localization and arguments: OK");
    Console.WriteLine("Embedded RU/EN catalogue, fallback, formatting, plural rules and key parity: OK");
    return 0;
}

if (args.Contains("--localization-test"))
{
    string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive", "state.json");
    byte[] sourceStateBytes = File.ReadAllBytes(path), hash = SHA256.HashData(sourceStateBytes);
    var state = JsonSerializer.Deserialize<StateStore.State>(sourceStateBytes) ?? throw new Exception("State not found");
    var testCatalog = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
    var result = GarageReader.EnrichUpgradeLocalization(state.Garage, GarageDiscovery.FindGameRoot(), testCatalog);
    if (result.Count != state.Garage.Count) throw new Exception("Entry count changed");
    int total = 0, translated = 0, categories = 0;
    for (int i = 0; i < result.Count; i++)
    {
        var oldEntry = state.Garage[i]; var enriched = result[i];
        if (oldEntry.InstanceId != enriched.InstanceId || oldEntry.CarId != enriched.CarId || oldEntry.Upgrades.Count != enriched.Upgrades.Count) throw new Exception("Identity/count changed");
        for (int j = 0; j < enriched.Upgrades.Count; j++)
        {
            var oldPart = oldEntry.Upgrades[j]; var part = enriched.Upgrades[j];
            if (oldPart.LengthMillimeters is not null && oldPart.LengthMillimeters != part.LengthMillimeters) throw new Exception("Existing part length changed");
            if ((part with { NameEnglish = oldPart.NameEnglish, CategoryEnglish = oldPart.CategoryEnglish, NameKey = oldPart.NameKey, CategoryKey = oldPart.CategoryKey, LengthMillimeters = oldPart.LengthMillimeters }) != oldPart) throw new Exception("Existing part fields changed");
            total++; if (!string.IsNullOrEmpty(part.NameEnglish)) translated++; if (!string.IsNullOrEmpty(part.CategoryEnglish)) categories++;
        }
    }
    var copy = new StateStore.State(2, DateTimeOffset.UtcNow, state.Owned, result.ToList(), state.Overrides ?? new());
    var backup = StateStore.ImportBackup(StateStore.ExportBackup(copy));
    if (JsonSerializer.Serialize(copy) != JsonSerializer.Serialize(backup)) throw new Exception("Backup roundtrip changed data");
    if (!hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(path)))) throw new Exception("Original state changed");
    Console.WriteLine($"Localization enrichment: {result.Count} cars, {total} upgrades, {translated} English names, {categories} English categories; original state unchanged; backup roundtrip OK");
    return 0;
}

if (args.Contains("--settings-test"))
{
    string? prior = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR");
    string dir = Path.Combine(Path.GetTempPath(), "ha-settings-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
    Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", dir);
    try
    {
        string path = Path.Combine(dir, "settings.json");
        File.WriteAllText(path, "{\"GameDirectory\":\"C:\\\\Games\\\\Forza\",\"FutureField\":{\"keep\":true}}");
        var settings = HorizonArchive.AppSettings.Read(); if (settings.GameDirectory != @"C:\Games\Forza" || settings.ZoomFactor != 1 || settings.StartupTab != "catalog" || settings.Language != "ru" || settings.Theme != "horizon") throw new Exception("Legacy migration");
        settings.ZoomFactor = 1.25; settings.StartupTab = "garage"; settings.Language = "en"; settings.Theme = "midnight"; HorizonArchive.AppSettings.Save(settings);
        var restored = HorizonArchive.AppSettings.Read(); using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (restored.GameDirectory != settings.GameDirectory || restored.ZoomFactor != 1.25 || restored.StartupTab != "garage" || restored.Language != "en" || restored.Theme != "midnight" || !doc.RootElement.GetProperty("FutureField").GetProperty("keep").GetBoolean()) throw new Exception("Settings roundtrip");
        string reference = "custom:" + Guid.NewGuid(), background = Guid.NewGuid().ToString(); restored.Theme = reference; restored.BackgroundId = background; restored.Background.Fit = "contain"; restored.Background.Opacity = .35; restored.Background.SurfaceOpacity = .65; restored.Background.VideoMuted = false; restored.Background.VideoVolume = .25; restored.Background.VideoSpeed = 1.5; restored.Background.VideoPauseUnfocused = true; restored.StartupTab = "last"; restored.LastTab = "garage"; restored.CarPreview.Mode = "custom"; restored.CarPreview.Color = "#123456"; restored.PartPreview.Mode = "transparent"; restored.ResourceSaving = true; restored.ShowLiveries = false; restored.ShowUpgradeImages = false; restored.RadarShowScale = false; restored.RadarHighlightBest = false; restored.CardColumns = "auto"; restored.CatalogView = "cards"; restored.GarageView = "table"; restored.RememberViews = true; restored.LastCatalogView = "table"; restored.LastGarageView = "cards"; HorizonArchive.AppSettings.Save(restored);
        if (HorizonArchive.AppSettings.Read().RadarShowScale || HorizonArchive.AppSettings.Read().RadarHighlightBest || !new HorizonArchive.AppSettings.Settings().RadarShowScale || !new HorizonArchive.AppSettings.Settings().RadarHighlightBest) throw new Exception("Radar settings roundtrip/defaults");
        restored.RadarFill = "always"; restored.RadarFillOpacity = .25; restored.RadarLineWidth = 4; HorizonArchive.AppSettings.Save(restored);
        var radarRestored = HorizonArchive.AppSettings.Read();
        if (radarRestored.RadarFill != "always" || radarRestored.RadarFillOpacity != .25 || radarRestored.RadarLineWidth != 4 || HorizonArchive.AppSettings.IsRadarStyleValid("bad", .1, 2) || HorizonArchive.AppSettings.IsRadarStyleValid("auto", .41, 2) || HorizonArchive.AppSettings.IsRadarStyleValid("auto", .1, 0)) throw new Exception("Radar style validation/roundtrip");
        radarRestored.RadarShowStock = false; radarRestored.RadarRememberReference = true; HorizonArchive.AppSettings.Save(radarRestored);
        if (HorizonArchive.AppSettings.Read().RadarShowStock || !HorizonArchive.AppSettings.Read().RadarRememberReference || !new HorizonArchive.AppSettings.Settings().RadarShowStock || new HorizonArchive.AppSettings.Settings().RadarRememberReference) throw new Exception("Radar stock/reference settings roundtrip/defaults");
        radarRestored.RememberFilters = true; HorizonArchive.AppSettings.Save(radarRestored);
        if (!HorizonArchive.AppSettings.Read().RememberFilters || new HorizonArchive.AppSettings.Settings().RememberFilters) throw new Exception("Remember filters roundtrip/defaults");
        radarRestored.RememberSorting = true; HorizonArchive.AppSettings.Save(radarRestored);
        if (!HorizonArchive.AppSettings.Read().RememberSorting || new HorizonArchive.AppSettings.Settings().RememberSorting) throw new Exception("Remember sorting roundtrip/defaults");
        radarRestored.RememberScroll = true; HorizonArchive.AppSettings.Save(radarRestored);
        if (!HorizonArchive.AppSettings.Read().RememberScroll || new HorizonArchive.AppSettings.Settings().RememberScroll) throw new Exception("Remember scroll roundtrip/defaults");
        radarRestored.Density = "compact"; HorizonArchive.AppSettings.Save(radarRestored);
        if (HorizonArchive.AppSettings.Read().Density != "compact" || new HorizonArchive.AppSettings.Settings().Density != "standard" || HorizonArchive.AppSettings.IsDensityValid("arbitrary")) throw new Exception("Density roundtrip/defaults");
        radarRestored.TextSize = "large"; HorizonArchive.AppSettings.Save(radarRestored);
        if (HorizonArchive.AppSettings.Read().TextSize != "large" || new HorizonArchive.AppSettings.Settings().TextSize != "standard" || HorizonArchive.AppSettings.IsTextSizeValid("arbitrary")) throw new Exception("Text size roundtrip/defaults");
        radarRestored.CornerStyle = "large"; radarRestored.InterfaceAnimations = false; HorizonArchive.AppSettings.Save(radarRestored);
        if (HorizonArchive.AppSettings.Read().CornerStyle != "large" || HorizonArchive.AppSettings.Read().InterfaceAnimations || new HorizonArchive.AppSettings.Settings().CornerStyle != "standard" || !new HorizonArchive.AppSettings.Settings().InterfaceAnimations || HorizonArchive.AppSettings.IsCornerStyleValid("arbitrary")) throw new Exception("Corner and animation settings roundtrip/defaults");
        radarRestored.LengthUnit = "in"; HorizonArchive.AppSettings.Save(radarRestored);
        if (HorizonArchive.AppSettings.Read().LengthUnit != "in" || new HorizonArchive.AppSettings.Settings().LengthUnit != "original" || HorizonArchive.AppSettings.IsLengthUnitValid("arbitrary")) throw new Exception("Length unit roundtrip/defaults");
        if (!HorizonArchive.AppSettings.Read().ResourceSaving || HorizonArchive.AppSettings.Read().ShowLiveries || HorizonArchive.AppSettings.Read().ShowUpgradeImages || HorizonArchive.AppSettings.Read().CardColumns != "auto" || HorizonArchive.AppSettings.IsCardColumnsValid("99") || HorizonArchive.AppSettings.Read().CarPreview.Color != "#123456" || HorizonArchive.AppSettings.Read().PartPreview.Mode != "transparent" || HorizonArchive.AppSettings.IsPreviewBackgroundValid(new() { Mode = "custom", Color = "url(x)" }) || !HorizonArchive.AppSettings.Read().RememberViews || HorizonArchive.AppSettings.Read().LastCatalogView != "table" || HorizonArchive.AppSettings.Read().LastGarageView != "cards" || HorizonArchive.AppSettings.Read().CatalogView != "cards" || HorizonArchive.AppSettings.Read().GarageView != "table" || HorizonArchive.AppSettings.Read().StartupTab != "last" || HorizonArchive.AppSettings.Read().LastTab != "garage" || HorizonArchive.AppSettings.Read().Background.Fit != "contain" || HorizonArchive.AppSettings.Read().Background.Opacity != .35 || HorizonArchive.AppSettings.Read().Background.SurfaceOpacity != .65 || HorizonArchive.AppSettings.Read().Background.VideoMuted || HorizonArchive.AppSettings.Read().Background.VideoVolume != .25 || HorizonArchive.AppSettings.Read().Background.VideoSpeed != 1.5 || !HorizonArchive.AppSettings.Read().Background.VideoPauseUnfocused || HorizonArchive.AppSettings.Read().Theme != reference || HorizonArchive.AppSettings.Read().BackgroundId != background || HorizonArchive.AppSettings.IsThemeAvailable(reference) || HorizonArchive.AppSettings.IsThemeReference("custom:not-a-guid")) throw new Exception("Settings roundtrip");
        restored.Background.Opacity = 2;
        try { HorizonArchive.AppSettings.Save(restored); throw new Exception("Invalid background accepted"); } catch (InvalidDataException) { }
        if (HorizonArchive.AppSettings.Read().Background.Opacity != .35) throw new Exception("Invalid background overwrote settings");
        File.WriteAllText(path, "{broken"); string original = File.ReadAllText(path);
        if (HorizonArchive.AppSettings.ReadOrDefault().ZoomFactor != 1) throw new Exception("Corrupt fallback");
        try { HorizonArchive.AppSettings.Read(); throw new Exception("Corrupt file accepted"); } catch (JsonException) { }
        if (File.ReadAllText(path) != original) throw new Exception("Corrupt file changed");
        if (HorizonArchive.AppSettings.ReadWithStatus().Error is null) throw new Exception("Missing corruption warning");
        string? backup = HorizonArchive.AppSettings.Recover();
        if (backup is null || File.ReadAllText(backup) != original || HorizonArchive.AppSettings.Read().ZoomFactor != 1) throw new Exception("Recovery or backup");
        File.WriteAllText(path, "{\"SchemaVersion\":999,\"FutureField\":true}");
        if (HorizonArchive.AppSettings.ReadWithStatus().Error is null) throw new Exception("Future version accepted");
        string future = File.ReadAllText(path); string? futureBackup = HorizonArchive.AppSettings.Recover();
        if (futureBackup is null || File.ReadAllText(futureBackup) != future) throw new Exception("Future version backup");
        Console.WriteLine("Settings migration, unknown fields, roundtrip, warnings and backup recovery: OK");
    }
    finally { Environment.SetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR", prior); Directory.Delete(dir, true); }
    return 0;
}

if (args.Contains("--tuning-audit"))
{
    var profilesForTuning = GarageDiscovery.FindProfiles();
    if (profilesForTuning.Count != 1) throw new InvalidOperationException("Audit requires one profile.");
    string sourcePath = profilesForTuning[0].Path;
    byte[] encrypted = File.ReadAllBytes(sourcePath), startHash = SHA256.HashData(encrypted);
    var entriesForTuning = GarageReader.Read(sourcePath, GarageDiscovery.FindGameRoot());
    var targets = entriesForTuning.Where(x => x.Name.Contains("Honda Beat", StringComparison.OrdinalIgnoreCase)).ToList();
    byte[] decrypted = Fh6Profile.Decrypt(encrypted); int dbStart = decrypted.AsSpan().IndexOf("SQLite format 3\0"u8);
    if (dbStart < 0) throw new InvalidDataException("SQLite not found.");
    byte[] dbBytes = decrypted[dbStart..]; int dbPageSize = BinaryPrimitives.ReadUInt16BigEndian(dbBytes.AsSpan(16, 2));
    if (dbPageSize == 1) dbPageSize = 65536;
    if (dbPageSize < 512 || dbBytes.Length % dbPageSize != 0) throw new InvalidDataException("Invalid page size.");
    BinaryPrimitives.WriteUInt32BigEndian(dbBytes.AsSpan(28, 4), (uint)(dbBytes.Length / dbPageSize));
    string auditDb = Path.Combine(Path.GetTempPath(), "ha-tuning-audit-" + Guid.NewGuid().ToString("N") + ".sqlite");
    try
    {
        File.WriteAllBytes(auditDb, dbBytes);
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = auditDb, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()); db.Open();
        var columns = new List<string>(); using (var schema = db.CreateCommand()) { schema.CommandText = "PRAGMA table_info(Career_Garage)"; using var rows = schema.ExecuteReader(); while (rows.Read()) if (rows.GetString(1).StartsWith("Tuning_", StringComparison.OrdinalIgnoreCase)) columns.Add(rows.GetString(1)); }
        Console.WriteLine($"Tuning columns: {columns.Count}");
        foreach (var target in targets)
        {
            using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT SpeedRating,HandlingRating,AccelerationRating,LaunchRating,BrakingRating,OffroadRating,SimPeakPower,SimPeakTorque,CurbWeight,TopSpeed," + string.Join(",", columns.Select(x => "\"" + x + "\"")) + " FROM Career_Garage WHERE Id=$id"; cmd.Parameters.AddWithValue("$id", target.InstanceId);
            using var rows = cmd.ExecuteReader(); if (rows.Read()) { Console.WriteLine("Honda Beat, instance " + target.InstanceId); for (int i=0;i<rows.FieldCount;i++) Console.WriteLine(rows.GetName(i) + "=" + (rows.IsDBNull(i) ? "NULL" : Convert.ToString(rows.GetValue(i), System.Globalization.CultureInfo.InvariantCulture))); }
        }
        foreach (string column in columns)
        {
            using var stats = db.CreateCommand(); stats.CommandText = $"SELECT COUNT(*), SUM(CASE WHEN \"{column}\"=-1 THEN 1 ELSE 0 END), MIN(\"{column}\"), MAX(\"{column}\") FROM Career_Garage WHERE \"{column}\" IS NOT NULL";
            using var row = stats.ExecuteReader(); if (row.Read()) Console.WriteLine($"range {column}: count={row.GetValue(0)}, minusOne={row.GetValue(1)}, min={row.GetValue(2)}, max={row.GetValue(3)}");
        }
        if (!startHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(sourcePath)))) throw new Exception("Original profile changed.");
        Console.WriteLine("Original profile hash unchanged.");
    }
    finally { File.Delete(auditDb); }
    return 0;
}

if (args.Contains("--engine-audit"))
{
    string root = GarageDiscovery.FindGameRoot();
    var found = GarageDiscovery.FindProfiles();
    if (found.Count != 1) throw new InvalidOperationException("Audit requires one profile.");
    var hash = SHA256.HashData(File.ReadAllBytes(found[0].Path));
    var auditEntries = GarageReader.Read(found[0].Path, root);
    var beat = auditEntries.Where(x => x.Name.Contains("Honda Beat", StringComparison.OrdinalIgnoreCase)).ToList();
    foreach (var car in beat)
        foreach (var item in car.Upgrades.Where(x => x.Slot is "Engine" or "Drivetrain"))
            Console.WriteLine($"Beat slot={item.Slot}, id={item.PartId}, level={item.Level}, name={item.Name}");
    string temp = Path.Combine(Path.GetTempPath(), "ha-engine-audit-" + Guid.NewGuid().ToString("N") + ".sqlite");
    try
    {
        File.WriteAllBytes(temp, Fh6GameDb.Decrypt(File.ReadAllBytes(Path.Combine(root, "media", "Stripped", "gamedbRC.slt"))).Plaintext);
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temp, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()); db.Open();
        foreach (string table in new[] { "List_UpgradeEngine", "List_UpgradeDrivetrain", "Upgrades", "UpgradeTypes" })
        {
            using var cols = db.CreateCommand(); cols.CommandText = "SELECT name FROM pragma_table_info($table)"; cols.Parameters.AddWithValue("$table", table);
            using var cr = cols.ExecuteReader(); var names = new List<string>(); while (cr.Read()) names.Add(cr.GetString(0));
            Console.WriteLine(table + " columns: " + string.Join(", ", names));
        }
        foreach (var item in beat.SelectMany(x => x.Upgrades).Where(x => x.Slot is "Engine" or "Drivetrain"))
        {
            using var cmd = db.CreateCommand(); cmd.CommandText = $"SELECT * FROM \"{GarageMetadata.UpgradeTables[item.Slot]}\" WHERE Id=$id"; cmd.Parameters.AddWithValue("$id", item.PartId);
            using var row = cmd.ExecuteReader(); while (row.Read()) for (int i = 0; i < row.FieldCount; i++) if (!row.IsDBNull(i)) Console.WriteLine($"{item.Slot}.{row.GetName(i)}={row.GetValue(i)}");
        }
        using (var z = ZipFile.OpenRead(Path.Combine(root,"media","Stripped","StringTables","EN.zip"))) Console.WriteLine("Relevant strings: " + string.Join(", ", z.Entries.Where(x => x.Name.Contains("Engine", StringComparison.OrdinalIgnoreCase) || x.Name.Contains("Drivetrain", StringComparison.OrdinalIgnoreCase) || x.Name.Contains("Upgrade", StringComparison.OrdinalIgnoreCase)).Select(x=>x.FullName)));
        if (!hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(found[0].Path)))) throw new Exception("Original profile changed.");
    }
    finally { File.Delete(temp); }
    return 0;
}

if (args.Contains("--backup-real-test"))
{
    var state = StateStore.Load() ?? throw new InvalidOperationException("Test state not found.");
    string backupBaseline = JsonSerializer.Serialize(state);
    var restored = StateStore.ImportBackup(StateStore.ExportBackup(state));
    if (backupBaseline != JsonSerializer.Serialize(restored)) throw new Exception("Backup roundtrip changed state.");
    Console.WriteLine($"Backup roundtrip: {state.Garage.Count} instances, {state.Owned.Count} owned, {state.Garage.Count(x => x.RawPi.HasValue)} raw PI values, {state.Garage.Count(x => x.Pi.HasValue)} displayed PI values, {state.Garage.Sum(x => x.Upgrades.Count)} upgrades preserved.");
    return 0;
}

if (args.Contains("--reconcile-test"))
{
    GarageReader.GarageEntry Entry(long instance, long car, string? name) => new(instance, car, "C", 413, 301, null, "Game name", name, "Make", 2000, false, Array.Empty<GarageMetadata.Upgrade>(), Array.Empty<GarageReader.PurchasedPart>());
    var cars = new[] { Entry(1, 1, "old"), Entry(2, 1, "old"), Entry(3, 2, "conflict"), Entry(4, 3, "unknown"), Entry(5, 4, "old-a"), Entry(6, 5, "old-b") };
    var marks = new Dictionary<string, bool> { ["old"] = false, ["conflict"] = true, ["new-conflict"] = false, ["old-a"] = true, ["old-b"] = false };
    var map = new Dictionary<long, string> { [1] = "new", [2] = "new-conflict", [4] = "same-new", [5] = "same-new" };
    var result = CatalogReconciliation.Apply(cars, marks, map, new HashSet<string> { "new", "new-conflict", "same-new" });
    if (result.Garage.Count != 6 || result.Garage[0].CatalogName != "new" || result.Garage[1].CatalogName != "new" || result.Garage[3].CatalogName != "unknown" || result.Garage[0].Pi != 413 || result.Overrides["old"] || result.Overrides["new"] || result.Overrides["new-conflict"] || result.Overrides.ContainsKey("same-new") || result.Overrides.Count != 6) throw new Exception("Reconciliation test failed");
    var allMarks = new Dictionary<string, bool> { ["unowned-old"] = true, ["ambiguous-old"] = true, ["absent-old"] = false };
    var oldMap = new Dictionary<long, string> { [100] = "unowned-old", [101] = "ambiguous-old", [102] = "ambiguous-old", [103] = "absent-old" };
    var newMap = new Dictionary<long, string> { [100] = "unowned-new", [101] = "ambiguous-new", [102] = "ambiguous-new" };
    var noGarage = CatalogReconciliation.Apply(Array.Empty<GarageReader.GarageEntry>(), allMarks, newMap, new HashSet<string> { "unowned-new", "ambiguous-new" }, oldMap);
    if (!noGarage.Overrides["unowned-new"] || !noGarage.Overrides.ContainsKey("unowned-old") || noGarage.Overrides.ContainsKey("ambiguous-new") || !noGarage.Overrides.ContainsKey("absent-old")) throw new Exception("Unowned reconciliation failed");
    Console.WriteLine("Duplicate instances, unknown ID, retained old override, rename, existing conflict, ambiguous target, and unowned manual marks: passed");
    return 0;
}

if (args.Contains("--backup-unknown-test"))
{
    var parts = new[] { new GarageReader.UnresolvedUpgrade("FrontBumper", 987654321) };
    var upgrades = new[] { new GarageMetadata.Upgrade("Brakes", 123, 2, "Test", "", null) };
    var bought = new[] { new GarageReader.PurchasedPart(4, 5, 600) };
    var first = new GarageReader.GarageEntry(1, 10, "C", 500, .4, "preview", "2000 Test car", "2000 Test car", "Test", 2000, true, upgrades, bought, "tune", "paint", parts, new GarageReader.CarRatings(6.7, 6.5, 10, 10, 10, 4.5));
    var second = first with { InstanceId = 2, Pi = 413, UnresolvedUpgrades = null };
    var state = new StateStore.State(2, DateTimeOffset.UtcNow, new() { "2000 Test car", "manual" }, new() { first, second }, new() { ["manual"] = true, ["missing"] = false });
    var restored = StateStore.ImportBackup(StateStore.ExportBackup(state));
    var expected = JsonSerializer.Serialize(state); var actual = JsonSerializer.Serialize(restored);
    if (expected != actual) throw new Exception("Backup roundtrip changed data.");
    var transfer = new { format = "HorizonArchiveBrowserTransfer", version = 1, owned = new[] { "2000 Test car", "manual" }, profile = new { version = 1, instances = new[] { new { instanceId = 1, carId = 10, name = "2000 Test car", catalogName = "2000 Test car", make = "Test", year = 2000, @class = "C", performanceIndex = 500, rawPerformanceIndex = .4, thumbnail = "preview", isFavorite = true, upgrades, purchasedParts = bought, tuneFileName = "tune", liveryFileName = "paint", unresolvedUpgrades = parts } } } };
    var imported = BrowserTransfer.Read(JsonSerializer.Serialize(transfer));
    if (imported.Garage.Count != 1 || imported.Garage[0].UnresolvedUpgrades?.Single().PartId != 987654321 || imported.Garage[0].PurchasedParts.Single().PricePaid != 600 || imported.Overrides?.GetValueOrDefault("manual") != true) throw new Exception("Browser transfer lost data.");
    Console.WriteLine("Backup roundtrip: duplicates, PI, upgrades, unknown detail, purchases and manual true/false preserved. Browser transfer: unknown detail and purchase preserved.");
    return 0;
}

if (args.Contains("--wheel-audit"))
{
    string root = GarageDiscovery.FindGameRoot(); string game = Path.Combine(root, "media", "Stripped", "gamedbRC.slt");
    byte[] original = File.ReadAllBytes(game); byte[] hash = SHA256.HashData(original);
    byte[] data = Fh6GameDb.Decrypt(original).Plaintext;
    string work = Path.Combine(Path.GetTempPath(), "HorizonArchive-wheel-audit-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(work);
    try
    {
        string path = Path.Combine(work, "copy.sqlite"); File.WriteAllBytes(path, data);
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()); db.Open();
        using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND (name LIKE '%wheel%' OR name LIKE '%rim%' OR name LIKE '%tire%') ORDER BY name";
        using var reader = cmd.ExecuteReader(); var tables = new List<string>(); while (reader.Read()) tables.Add(reader.GetString(0)); reader.Close();
        foreach (var table in tables)
        {
            using var columns = db.CreateCommand(); columns.CommandText = "SELECT name FROM pragma_table_info($table)"; columns.Parameters.AddWithValue("$table", table);
            using var r = columns.ExecuteReader(); var names = new List<string>(); while (r.Read()) names.Add(r.GetString(0));
            Console.WriteLine(table + ": " + string.Join(", ", names));
        }
        var found = GarageDiscovery.FindProfiles(); if (found.Count != 1) throw new InvalidOperationException("Audit requires one profile.");
        byte[] source = File.ReadAllBytes(found[0].Path); byte[] profileHash = SHA256.HashData(source); byte[] plain = Fh6Profile.Decrypt(source);
        int offset = plain.AsSpan().IndexOf("SQLite format 3\0"u8); if (offset < 0) throw new InvalidDataException("SQLite not found.");
        byte[] profileCopy = plain[offset..]; int page = BinaryPrimitives.ReadUInt16BigEndian(profileCopy.AsSpan(16, 2)); if (page == 1) page = 65536;
        if (page < 512 || profileCopy.Length % page != 0) throw new InvalidDataException("Invalid page size.");
        BinaryPrimitives.WriteUInt32BigEndian(profileCopy.AsSpan(28, 4), (uint)(profileCopy.Length / page)); string profilePath = Path.Combine(work, "profile.sqlite"); File.WriteAllBytes(profilePath, profileCopy);
        using (var attach = db.CreateCommand()) { attach.CommandText = "ATTACH DATABASE $path AS profile"; attach.Parameters.AddWithValue("$path", profilePath); attach.ExecuteNonQuery(); }
        using (var stats = db.CreateCommand())
        {
            stats.CommandText = "SELECT COUNT(*), SUM(CASE WHEN WheelStyle>0 THEN 1 ELSE 0 END), SUM(CASE WHEN w.ID IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN s.WheelStyleID IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN TireBrand>0 THEN 1 ELSE 0 END), SUM(CASE WHEN m.Id IS NOT NULL THEN 1 ELSE 0 END) FROM profile.Career_Garage g LEFT JOIN List_Wheels w ON w.ID=g.WheelStyle LEFT JOIN List_WheelStyle s ON s.WheelStyleID=g.WheelStyle LEFT JOIN List_PartManufacturer m ON m.Id=g.TireBrand";
            using var r=stats.ExecuteReader(); r.Read(); Console.WriteLine($"Profile rows={r.GetValue(0)}, nonzero WheelStyle={r.GetValue(1)}, matches List_Wheels={r.GetValue(2)}, matches List_WheelStyle={r.GetValue(3)}, nonzero TireBrand={r.GetValue(4)}, matches manufacturer={r.GetValue(5)}");
        }
        using (var rearStats = db.CreateCommand())
        {
            rearStats.CommandText = "SELECT SUM(CASE WHEN WheelStyleRear>0 THEN 1 ELSE 0 END), SUM(CASE WHEN WheelStyleRear>0 AND w.ID IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN WheelStyleRear>0 AND WheelStyleRear<>WheelStyle THEN 1 ELSE 0 END), SUM(CASE WHEN WheelStyle>0 AND fw.IsStock<>0 THEN 1 ELSE 0 END) FROM profile.Career_Garage g LEFT JOIN List_Wheels w ON w.ID=g.WheelStyleRear LEFT JOIN List_Wheels fw ON fw.ID=g.WheelStyle";
            using var r=rearStats.ExecuteReader(); r.Read(); Console.WriteLine($"Rear nonzero={r.GetValue(0)}, rear matches={r.GetValue(1)}, rear differs={r.GetValue(2)}, front marked stock={r.GetValue(3)}");
        }
        using (var samples = db.CreateCommand())
        {
            samples.CommandText = "SELECT g.CarId, g.WheelStyle, g.WheelStyleRear, w.DisplayName, w.MediaName, m.PartManufacturer, w.IconPath FROM profile.Career_Garage g LEFT JOIN List_Wheels w ON w.ID=g.WheelStyle LEFT JOIN List_PartManufacturer m ON m.Id=w.PartManufacturerID WHERE g.WheelStyle>0 LIMIT 8";
            using var r=samples.ExecuteReader(); while(r.Read()) Console.WriteLine("Wheel sample: " + string.Join(" | ", Enumerable.Range(0,r.FieldCount).Select(i => r.IsDBNull(i)?"NULL":r.GetValue(i).ToString())));
        }
        using (var z = ZipFile.OpenRead(Path.Combine(root,"media","Stripped","StringTables","EN.zip"))) Console.WriteLine("Wheel localization tables: " + string.Join(", ", z.Entries.Where(x => x.Name.Contains("wheel", StringComparison.OrdinalIgnoreCase) || x.Name.Contains("rim", StringComparison.OrdinalIgnoreCase)).Select(x=>x.FullName)));
        if (!profileHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(found[0].Path)))) throw new Exception("Original profile changed.");
        string uiTextures = Path.Combine(root, "media", "UI", "Textures");
        if (Directory.Exists(uiTextures)) foreach (string file in Directory.EnumerateFiles(uiTextures, "*wheel*", SearchOption.AllDirectories).Take(40)) Console.WriteLine("Wheel texture archive: " + Path.GetRelativePath(root,file));
        if (!hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(game)))) throw new Exception("Original GameDB changed.");
        Console.WriteLine("GameDB hash unchanged.");
    }
    finally { Directory.Delete(work, true); }
    return 0;
}

if (args.Contains("--slot-audit"))
{
    var found = GarageDiscovery.FindProfiles();
    if (found.Count != 1) throw new InvalidOperationException("Audit requires one detected profile.");
    byte[] original = File.ReadAllBytes(found[0].Path); var initialHash = SHA256.HashData(original);
    byte[] plain = Fh6Profile.Decrypt(original); int offset = plain.AsSpan().IndexOf("SQLite format 3\0"u8);
    if (offset < 0) throw new InvalidDataException("SQLite not found.");
    byte[] sqlite = plain[offset..]; int page = BinaryPrimitives.ReadUInt16BigEndian(sqlite.AsSpan(16, 2)); if (page == 1) page = 65536;
    if (page < 512 || sqlite.Length % page != 0) throw new InvalidDataException("Invalid page size.");
    BinaryPrimitives.WriteUInt32BigEndian(sqlite.AsSpan(28, 4), (uint)(sqlite.Length / page));
    string work = Path.Combine(Path.GetTempPath(), "HorizonArchive-slot-audit-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(work);
    try
    {
        string path = Path.Combine(work, "copy.sqlite"); File.WriteAllBytes(path, sqlite);
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()); db.Open();
        using var cmd = db.CreateCommand(); cmd.CommandText = "PRAGMA table_info(Career_Garage)"; using var reader = cmd.ExecuteReader();
        var fields = new List<(string Name, string Type)>(); while (reader.Read()) fields.Add((reader.GetString(1), reader.GetString(2)));
        Console.WriteLine($"Garage columns: {fields.Count}; mapped upgrade slots: {fields.Count(x => GarageMetadata.UpgradeTables.ContainsKey(x.Name))}");
        foreach (var field in fields.Where(x => !GarageMetadata.UpgradeTables.ContainsKey(x.Name))) Console.WriteLine($"Unmapped: {field.Name} [{field.Type}]");
        reader.Close();
        var tuningFields = fields.Where(x => x.Name.StartsWith("Tuning_", StringComparison.Ordinal)).ToArray();
        Console.WriteLine($"Tuning fields: {tuningFields.Length}");
        using var sample = db.CreateCommand(); sample.CommandText = "SELECT Tuning_frontTirePressure, Tuning_finalDriveRatio, Tuning_frontCamber, Tuning_frontSpring, Tuning_frontRideHeight FROM Career_Garage WHERE CarId=4199 LIMIT 1";
        using var tune = sample.ExecuteReader(); if (tune.Read()) for (int i = 0; i < tune.FieldCount; i++) Console.WriteLine($"Example {tune.GetName(i)}: {(tune.IsDBNull(i) ? "NULL" : tune.GetValue(i))}");
        if (!initialHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(found[0].Path)))) throw new Exception("Original profile changed.");
        Console.WriteLine("Original profile hash unchanged.");
    }
    finally { Directory.Delete(work, true); }
    return 0;
}

if (args.Contains("--unknown-part-test"))
{
    var found = GarageDiscovery.FindProfiles();
    if (found.Count != 1) throw new InvalidOperationException("Test requires one detected profile.");
    var original = File.ReadAllBytes(found[0].Path);
    var initialHash = SHA256.HashData(original);
    var plain = Fh6Profile.Decrypt(original, out var info);
    int offset = plain.AsSpan().IndexOf("SQLite format 3\0"u8);
    if (offset < 0) throw new InvalidDataException("SQLite not found.");
    byte[] sqlite = plain[offset..];
    int pageSize = BinaryPrimitives.ReadUInt16BigEndian(sqlite.AsSpan(16, 2));
    if (pageSize == 1) pageSize = 65536;
    if (pageSize < 512 || sqlite.Length % pageSize != 0) throw new InvalidDataException("Invalid page size.");
    BinaryPrimitives.WriteUInt32BigEndian(sqlite.AsSpan(28, 4), (uint)(sqlite.Length / pageSize));
    string work = Path.Combine(Path.GetTempPath(), "HorizonArchive-unknown-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(work);
    try
    {
        string dbPath = Path.Combine(work, "copy.sqlite");
        File.WriteAllBytes(dbPath, sqlite);
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath, Pooling = false }.ToString()))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = "UPDATE Career_Garage SET FrontBumper = 987654321, WheelStyle = 13847, WheelStyleRear = 13146 WHERE Id = 5";
            if (cmd.ExecuteNonQuery() != 1) throw new InvalidDataException("Test instance missing.");
        }
        var editedDb = File.ReadAllBytes(dbPath);
        var editedPlain = new byte[offset + editedDb.Length];
        plain.AsSpan(0, offset).CopyTo(editedPlain);
        editedDb.CopyTo(editedPlain, offset);
        string testPath = Path.Combine(work, "C_ProfileData");
        File.WriteAllBytes(testPath, Fh6Profile.Encrypt(editedPlain, info.Iv));
        var testEntries = GarageReader.Read(testPath, GarageDiscovery.FindGameRoot());
        var test = testEntries.Single(x => x.InstanceId == 5);
        if (test.UnresolvedUpgrades?.Any(x => x.Slot == "FrontBumper" && x.PartId == 987654321) != true) throw new Exception("Unknown part was not preserved.");
        if (!test.Upgrades.Any(x => x.Slot == "WheelStyleFront" && x.PartId == 13847 && x.Name == "MR102") || !test.Upgrades.Any(x => x.Slot == "WheelStyleRear" && x.PartId == 13146 && x.Name == "859")) throw new Exception("Different front and rear wheels not preserved.");
        if (!initialHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(found[0].Path)))) throw new Exception("Original profile changed.");
        Console.WriteLine($"Encrypted copy: {testEntries.Count} instances; synthetic unknown bumper and different front/rear wheels preserved; original hash unchanged.");
    }
    finally { Directory.Delete(work, true); }
    return 0;
}

var profiles = GarageDiscovery.FindProfiles();
bool json = args.Contains("--json");
if (!json) Console.WriteLine($"FH6 profiles: {profiles.Count}");
if (profiles.Count != 1)
{
    Console.Error.WriteLine("Comparison requires exactly one automatically discovered FH6 profile.");
    return 2;
}
string profile = profiles[0].Path;
string gameRoot = GarageDiscovery.FindGameRoot();
if (!json) Console.WriteLine("Installed GameDB found: " + Directory.Exists(gameRoot));
string before = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(profile)));
var catalog = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "cars.json")),
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
var entries = GarageReader.Read(profile, gameRoot, catalog);
string after = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(profile)));
if (json) Console.WriteLine(JsonSerializer.Serialize(entries));
else
{
    Console.WriteLine($"Instances: {entries.Count}; distinct cars: {entries.Select(x => x.CarId).Distinct().Count()}; matched: {entries.Count(x => x.CatalogName is not null)}; upgrades: {entries.Sum(x => x.Upgrades.Count)}; profile unchanged: {before == after}");
    foreach (var entry in entries.Where(x => x.CarId is 4199 or 1533))
        Console.WriteLine($"Car {entry.CarId}, instance {entry.InstanceId}, class {entry.Class}, PI {entry.Pi}, raw {entry.RawPi:R}");
}
return before == after ? 0 : 1;

sealed class FixtureHttpHandler(Func<HttpResponseMessage> response) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(response());
}
