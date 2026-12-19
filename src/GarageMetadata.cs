using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace HorizonArchive;

/// <summary>Read-only localization and catalogue mapping for FH6 game data.</summary>
internal sealed class GarageMetadata
{
    internal sealed record CarInfo(long Id, string Name, string? CatalogName, string Make, int Year, GarageReader.CarRatings? StockRatings, long? BaseCost);
    internal sealed record Upgrade(string Slot, long PartId, int? Level, string Name, string IconPath, string? IconAsset, string? Details = null, string? Manufacturer = null, string? Category = null, string? NameEnglish = null, string? CategoryEnglish = null, string? NameKey = null, string? CategoryKey = null, double? LengthMillimeters = null)
    {
        public string Display => string.IsNullOrWhiteSpace(Name) ? $"{Slot} · уровень {Level?.ToString() ?? "?"}" : Name;
    }

    // Official catalogue names differ from the installed GameDB for these exact cars.
    // Match only the known CarId and exact catalogue title; normal matching handles corrected titles.
    private static readonly IReadOnlyDictionary<long, string> CatalogNameOverrides = new Dictionary<long, string>
    {
        [4254] = "2001 Honda #33 Integra WTAC",
        [3624] = "1987 Porsche Carrera Coupe 'Luftauto 002'",
        [2487] = "2016 Honda S2260 Alpha"
    };

    private readonly Dictionary<long, CarInfo> cars = new();
    private readonly Dictionary<(string, int), List<(string Name, string? English, string Icon, string? Key)>> upgradeNames = new();
    private readonly Dictionary<(string, long), (Upgrade? Upgrade, bool Unresolved)> upgradeCache = new();
    private readonly Dictionary<long, string> manufacturers = new();
    private readonly Dictionary<string, (string Russian, string? English, string? Key)> categories = new();
    private readonly SqliteConnection game;

    internal static readonly Dictionary<string, string> UpgradeTables = new()
    {
        ["Engine"]="List_UpgradeEngine", ["Drivetrain"]="List_UpgradeDrivetrain", ["CarBody"]="List_UpgradeCarBody", ["Motor"]="List_UpgradeMotor",
        ["Brakes"]="List_UpgradeBrakes", ["SpringDamper"]="List_UpgradeSpringDamper", ["AntiSwayFront"]="List_UpgradeAntiSwayFront", ["AntiSwayRear"]="List_UpgradeAntiSwayRear",
        ["TireCompound"]="List_UpgradeTireCompound", ["RearWing"]="List_UpgradeRearWing", ["RimSizeFront"]="List_UpgradeRimSizeFront", ["RimSizeRear"]="List_UpgradeRimSizeRear",
        ["Camshaft"]="List_UpgradeEngineCamshaft", ["Valves"]="List_UpgradeEngineValves", ["Displacement"]="List_UpgradeEngineDisplacement", ["PistonsCompression"]="List_UpgradeEnginePistonsCompression",
        ["FuelSystem"]="List_UpgradeEngineFuelSystem", ["Ignition"]="List_UpgradeEngineIgnition", ["Exhaust"]="List_UpgradeEngineExhaust", ["Intake"]="List_UpgradeEngineIntake",
        ["Flywheel"]="List_UpgradeEngineFlywheel", ["Manifold"]="List_UpgradeEngineManifold", ["RestrictorPlate"]="List_UpgradeEngineRestrictorPlate", ["OilCooling"]="List_UpgradeEngineOilCooling",
        ["SingleTurbo"]="List_UpgradeEngineTurboSingle", ["TwinTurbo"]="List_UpgradeEngineTurboTwin", ["QuadTurbo"]="List_UpgradeEngineTurboQuad", ["SuperchargerCSC"]="List_UpgradeEngineCSC",
        ["SuperchargerDSC"]="List_UpgradeEngineDSC", ["Intercooler"]="List_UpgradeEngineIntercooler", ["Clutch"]="List_UpgradeDrivetrainClutch", ["Transmission"]="List_UpgradeDrivetrainTransmission",
        ["Driveline"]="List_UpgradeDrivetrainDriveline", ["Differential"]="List_UpgradeDrivetrainDifferential", ["FrontBumper"]="List_UpgradeCarBodyFrontBumper", ["RearBumper"]="List_UpgradeCarBodyRearBumper",
        ["Hood"]="List_UpgradeCarBodyHood", ["SideSkirts"]="List_UpgradeCarBodySideSkirt", ["TireWidthFront"]="List_UpgradeCarBodyTireWidthFront", ["TireWidthRear"]="List_UpgradeCarBodyTireWidthRear",
        ["WeightReduction"]="List_UpgradeCarBodyWeight", ["ChassisStiffness"]="List_UpgradeCarBodyChassisStiffness", ["TrackSpacingFront"]="List_UpgradeCarBodyTrackSpacingFront", ["TrackSpacingRear"]="List_UpgradeCarBodyTrackSpacingRear",
        ["FrontAspectRatio"]="List_UpgradeCarBodyTireAspectRatioFront", ["RearAspectRatio"]="List_UpgradeCarBodyTireAspectRatioRear", ["MotorParts"]="List_UpgradeMotorParts"
    };

    internal GarageMetadata(SqliteConnection game, string gameRoot, IReadOnlyList<Car> catalog)
    {
        this.game = game;
        string strings = Path.Combine(gameRoot, "media", "Stripped", "StringTables");
        using var english = ZipFile.OpenRead(Path.Combine(strings, "EN.zip"));
        var carStrings = ReadStrings(english, "Data_Car.str");
        var makeStrings = ReadStrings(english, "List_CarMake.str");
        try
        {
            var manufacturerStrings = ReadStrings(english, "List_PartManufacturer.str");
            using var makes = game.CreateCommand();
            makes.CommandText = "SELECT Id, PartManufacturer FROM List_PartManufacturer";
            using var rows = makes.ExecuteReader();
            while (rows.Read())
            {
                if (rows.IsDBNull(1)) continue;
                string value = Resolve(rows.GetString(1), manufacturerStrings);
                if (!string.IsNullOrWhiteSpace(value) && !value.StartsWith("_&", StringComparison.Ordinal)) manufacturers[rows.GetInt64(0)] = value;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or SqliteException) { }
        Dictionary<uint, string> upgradeStrings = new();
        try { using var russian = ZipFile.OpenRead(Path.Combine(strings, "RU.zip")); upgradeStrings = ReadStrings(russian, "Upgrades.str"); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
        Dictionary<uint, string> areaStrings = new();
        try { using var ru = ZipFile.OpenRead(Path.Combine(strings, "RU.zip")); areaStrings = ReadStrings(ru, "UpgradeAreas.str"); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
        Dictionary<uint, string> englishAreas = new();
        try { englishAreas = ReadStrings(english, "UpgradeAreas.str"); }
        catch (Exception ex) when (ex is IOException or InvalidDataException) { }
        using (var areas = game.CreateCommand())
        {
            areas.CommandText = "SELECT t.PartName, a.Name FROM UpgradeAreaForUpgradeType x JOIN UpgradeTypes t ON t.id=x.UpgradeTypeId JOIN UpgradeAreas a ON a.id=x.UpgradeAreaId WHERE a.id BETWEEN 1 AND 9 ORDER BY a.id";
            using var ar = areas.ExecuteReader();
            while (ar.Read())
            {
                string reference = ar.GetString(1), ru = Resolve(reference, areaStrings), en = Resolve(reference, englishAreas);
                if (en.StartsWith("_&", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(en)) en = "";
                if (ru.StartsWith("_&", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(ru)) ru = en;
                if (!string.IsNullOrWhiteSpace(ru)) categories.TryAdd(ar.GetString(0), (ru, string.IsNullOrEmpty(en) ? null : en, reference.StartsWith("_&", StringComparison.Ordinal) ? reference : null));
            }
        }
        Dictionary<uint, string> englishUpgrades = new();
        try { englishUpgrades = ReadStrings(english, "Upgrades.str"); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }

        var byNormal = new Dictionary<string, Car>();
        foreach (var car in catalog) byNormal[Normalize(car.Name)] = car;
        using var command = game.CreateCommand();
        bool hasBaseCost;
        using (var schema = game.CreateCommand())
        {
            schema.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Data_Car') WHERE name = 'BaseCost'";
            hasBaseCost = Convert.ToInt64(schema.ExecuteScalar()) > 0;
        }
        command.CommandText = "SELECT c.Id, c.Year, c.MakeID, c.DisplayName, m.DisplayName, c.SpeedRating, c.HandlingRating, c.AccelerationRating, c.LaunchRating, c.BrakingRating, c.OffroadRating, " + (hasBaseCost ? "c.BaseCost" : "NULL") + " FROM Data_Car c LEFT JOIN List_CarMake m ON c.MakeID=m.ID";
        using (var rows = command.ExecuteReader())
        {
            while (rows.Read())
            {
                long id = rows.GetInt64(0); int year = rows.IsDBNull(1) ? 0 : rows.GetInt32(1);
                string make = rows.IsDBNull(4) ? rows.GetValue(2).ToString() ?? "" : Resolve(rows.GetString(4), makeStrings);
                string model = rows.IsDBNull(3) ? "" : Resolve(rows.GetString(3), carStrings);
                var models = new List<string> { model };
                if (Normalize(model).StartsWith(Normalize(make), StringComparison.Ordinal) && model.Length >= make.Length) models.Add(model[make.Length..].Trim());
                if (Normalize(make).StartsWith("mercedesamg") && Normalize(model).StartsWith("amg") && model.Length >= 3) models.Add(model[3..].Trim());
                Car? matched = models.Select(m => byNormal.GetValueOrDefault(Normalize($"{year} {make} {m}"))).FirstOrDefault(c => c is not null);
                if (matched is null && CatalogNameOverrides.TryGetValue(id, out string? officialName))
                {
                    var aliases = catalog.Where(c => string.Equals(c.Name, officialName, StringComparison.Ordinal)).Take(2).ToList();
                    if (aliases.Count == 1) matched = aliases[0];
                }
                if (matched is null)
                {
                    string ym = Normalize($"{year} {make}");
                    var possible = catalog.Where(c => Normalize(c.Name).Contains(ym) && models.Any(m => Normalize(m).Length > 0 && Normalize(c.Name).Contains(Normalize(m)))).ToList();
                    if (possible.Count == 1) matched = possible[0];
                }
                if (matched is null)
                {
                    string desired = Normalize($"{make} {models[0]}");
                    var possible = catalog.Where(c => System.Text.RegularExpressions.Regex.Replace(Normalize(c.Name), @"^\d{4}", "") == desired).ToList();
                    if (possible.Count == 1) matched = possible[0];
                }
                if (matched is null)
                {
                    var possible = catalog.Where(c => Normalize(c.Name).Contains(Normalize(make)) && models.Any(m => Normalize(m).Length > 0 && Normalize(c.Name).Contains(Normalize(m)))).ToList();
                    if (possible.Count == 1) matched = possible[0];
                }
                var values = Enumerable.Range(5, 6).Select(i => rows.IsDBNull(i) ? double.NaN : Convert.ToDouble(rows.GetValue(i))).ToArray();
                GarageReader.CarRatings? stock = values.All(v => double.IsFinite(v) && v >= 0 && v <= 10) ? new(values[0], values[1], values[2], values[3], values[4], values[5]) : null;
                string? rawCost = rows.IsDBNull(11) ? null : Convert.ToString(rows.GetValue(11), CultureInfo.InvariantCulture);
                long? cost = long.TryParse(rawCost, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedCost) && parsedCost > 0 ? parsedCost : null;
                cars[id] = new(id, $"{year} {make} {model}", matched?.Name, make, year, stock, cost);
            }
        }
        using var upgrades = game.CreateCommand();
        upgrades.CommandText = "SELECT t.PartName, u.Level, u.Name, u.IconPath FROM Upgrades u JOIN UpgradeTypes t ON CAST(u.TypeId AS INTEGER) = t.id WHERE t.IsException = 0 AND u.IsException = 0";
        using var upgradeRows = upgrades.ExecuteReader();
        while (upgradeRows.Read())
        {
            if (upgradeRows.IsDBNull(0) || upgradeRows.IsDBNull(1)) continue;
            var key = (upgradeRows.GetString(0), upgradeRows.GetInt32(1));
            string reference = upgradeRows.IsDBNull(2) ? "" : upgradeRows.GetString(2);
            string name = Resolve(reference, upgradeStrings), en = Resolve(reference, englishUpgrades);
            if (en.StartsWith("_&", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(en)) en = "";
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("_&", StringComparison.Ordinal)) name = en;
            string icon = upgradeRows.IsDBNull(3) ? "" : upgradeRows.GetString(3);
            if (!upgradeNames.TryGetValue(key, out var choices)) upgradeNames[key] = choices = new();
            choices.Add((name, string.IsNullOrEmpty(en) ? null : en, icon, reference.StartsWith("_&", StringComparison.Ordinal) ? reference : null));
        }
    }

    internal CarInfo? FindCar(long id) => cars.GetValueOrDefault(id);
    internal IEnumerable<CarInfo> AllCars() => cars.Values;

    internal (Upgrade? Upgrade, bool Unresolved) FindWheel(string slot, long id)
    {
        var key = (slot, id);
        if (upgradeCache.TryGetValue(key, out var cached)) return cached;
        try
        {
            using var command = game.CreateCommand();
            command.CommandText = "SELECT DisplayName, PartManufacturerID, IsStock, IconPath FROM List_Wheels WHERE ID=$id LIMIT 1";
            command.Parameters.AddWithValue("$id", id);
            using var row = command.ExecuteReader();
            if (!row.Read()) return upgradeCache[key] = (null, true);
            if (!row.IsDBNull(2) && row.GetInt64(2) != 0) return upgradeCache[key] = (null, false);
            string name = row.IsDBNull(0) ? "" : row.GetString(0);
            string? maker = row.IsDBNull(1) ? null : manufacturers.GetValueOrDefault(row.GetInt64(1));
            string iconName = row.IsDBNull(3) ? "" : row.GetString(3);
            string icon = System.Text.RegularExpressions.Regex.IsMatch(iconName, @"\A[A-Za-z0-9_-]+\z")
                ? @"\Upgrade_Parts\Tire_Rims\Licensed_Rims\" + iconName + ".swatchbin" : "";
            var category = categories.GetValueOrDefault(slot == "WheelStyleFront" ? "WheelStyle" : slot);
            return upgradeCache[key] = (new(slot, id, null, name, icon, null, Manufacturer: maker, Category: category.Russian, NameEnglish: name, CategoryEnglish: category.English, CategoryKey: category.Key), false);
        }
        catch (SqliteException) { return upgradeCache[key] = (null, true); }
    }

    internal (Upgrade? Upgrade, bool Unresolved) FindUpgrade(string slot, long id)
    {
        var key = (slot, id);
        if (upgradeCache.TryGetValue(key, out var cached)) return cached;
        if (!UpgradeTables.TryGetValue(slot, out var table)) return (null, true);
        try
        {
            using var command = game.CreateCommand();
            string detailColumn = slot switch
            {
                "TireWidthFront" => "FrontTireWidth", "TireWidthRear" => "RearTireWidth",
                "RimSizeFront" => "FrontWheelDiameter", "RimSizeRear" => "RearWheelDiameter",
                _ => "NULL"
            };
            string manufacturerColumn = slot is "FrontBumper" or "RearWing" or "Hood" ? "ManufacturerId" : "NULL";
            string specificColumn = slot switch
            {
                "Engine" => "(SELECT EngineName FROM Data_Engine WHERE EngineID = t.EngineID)",
                "Motor" => "(SELECT MotorName FROM Data_Motor WHERE MotorID = t.MotorID)",
                "Drivetrain" => "(SELECT dt.DriveType FROM Data_Drivetrain d JOIN List_DriveType dt ON dt.ID = d.DrivetypeID WHERE d.DrivetrainID = t.DrivetrainID)",
                _ => "NULL"
            };
            command.CommandText = $"SELECT IsStock, Level, {detailColumn}, {manufacturerColumn}, {specificColumn} FROM \"{table}\" t WHERE Id=$id LIMIT 1";
            command.Parameters.AddWithValue("$id", id);
            using var row = command.ExecuteReader();
            if (!row.Read()) return upgradeCache[key] = (null, true);
            if (!row.IsDBNull(0) && row.GetInt64(0) != 0) return upgradeCache[key] = (null, false);
            int? level = row.IsDBNull(1) ? null : row.GetInt32(1);
            int detailValue = row.IsDBNull(2) ? 0 : row.GetInt32(2);
            string? details = detailValue <= 0 ? null : slot switch
            {
                "TireWidthFront" or "TireWidthRear" => $"{detailValue} мм",
                "RimSizeFront" or "RimSizeRear" => $"{detailValue}″",
                _ => null
            };
            double? lengthMillimeters = detailValue <= 0 ? null : slot switch
            {
                "TireWidthFront" or "TireWidthRear" => detailValue,
                "RimSizeFront" or "RimSizeRear" => detailValue * 25.4,
                _ => null
            };
            string? manufacturer = row.IsDBNull(3) ? null : manufacturers.GetValueOrDefault(row.GetInt64(3));
            var candidates = level.HasValue ? upgradeNames.GetValueOrDefault((slot, level.Value)) : null;
            var choice = candidates?.Count == 1 ? candidates[0] : (Name: "", English: (string?)null, Icon: "", Key: (string?)null);
            string specific = row.IsDBNull(4) ? "" : row.GetString(4);
            if (slot is "Engine" or "Motor" && !string.IsNullOrWhiteSpace(specific) && !specific.StartsWith("_&", StringComparison.Ordinal)) { choice.Name = specific; choice.English = specific; choice.Key = null; }
            if (slot == "Drivetrain")
            {
                var drive = specific.ToUpperInvariant();
                choice.Name = drive switch { "AWD" => "Полный привод (AWD)", "RWD" => "Задний привод (RWD)", "FWD" => "Передний привод (FWD)", _ => choice.Name };
                choice.English = drive switch { "AWD" => "All-wheel drive (AWD)", "RWD" => "Rear-wheel drive (RWD)", "FWD" => "Front-wheel drive (FWD)", _ => choice.English };
                if (drive is "AWD" or "RWD" or "FWD") choice.Key = null;
            }
            if (slot is "Engine" or "Drivetrain" or "Motor")
            {
                var general = upgradeNames.GetValueOrDefault((slot, -1));
                if (general?.Count == 1 && string.IsNullOrEmpty(choice.Icon)) choice.Icon = general[0].Icon;
            }
            const string marker = "\\upgrade_parts\\";
            string icon = choice.Icon.ToLowerInvariant(); int at = icon.IndexOf(marker, StringComparison.Ordinal);
            string? asset = at >= 0 ? "assets/upgrade-icons/" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(icon[(at + marker.Length)..].Replace('\\', '/')))).ToLowerInvariant() + ".png" : null;
            var category = categories.GetValueOrDefault(slot);
            return upgradeCache[key] = (new(slot, id, level, choice.Name, choice.Icon, asset, details, manufacturer, category.Russian, choice.English, category.English, choice.Key, category.Key, lengthMillimeters), false);
        }
        catch (SqliteException) { return upgradeCache[key] = (null, true); }
    }

    private static string Normalize(string value)
    {
        var sb = new StringBuilder();
        foreach (char c in value.Normalize(NormalizationForm.FormKD).ToLowerInvariant())
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) sb.Append(c);
        return sb.ToString();
    }

    private static string Resolve(string reference, Dictionary<uint, string> strings)
    {
        if (!reference.StartsWith("_&")) return reference;
        string number = reference[2..];
        uint key;
        if (ulong.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong u)) key = unchecked((uint)u);
        else if (long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long s)) key = unchecked((uint)s);
        else return reference;
        return strings.GetValueOrDefault(key, reference);
    }

    internal static Dictionary<uint, string> ReadStrings(ZipArchive archive, string name)
    {
        var entry = archive.GetEntry(name) ?? throw new InvalidDataException(NativeLocalization.Text("error.stringTableMissing", ("name", name)));
        using var stream = entry.Open(); using var buffer = new MemoryStream(); stream.CopyTo(buffer);
        byte[] data = buffer.ToArray();
        if (data.Length < 140 || BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(128)) != 0x20000) throw new InvalidDataException(NativeLocalization.Text("error.stringTableUnsupported"));
        int pos = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(132)));
        if (pos < 0 || pos > data.Length - 12) throw new InvalidDataException(NativeLocalization.Text("error.stringTableOffset"));
        int size = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 4)));
        int count = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 8)));
        if (count > 100000) throw new InvalidDataException(NativeLocalization.Text("error.stringTableLarge"));
        int blob = checked(pos + 12 + count * 8), end = checked(blob + size);
        if (blob > data.Length || end > data.Length) throw new InvalidDataException(NativeLocalization.Text("error.stringTableTruncated"));
        var result = new Dictionary<uint, string>();
        for (int i = 0; i < count; i++)
        {
            uint key = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 12 + i * 8));
            int off = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 16 + i * 8)));
            if (off >= size) continue;
            int start = blob + off, zero = Array.IndexOf(data, (byte)0, start, end - start);
            if (zero >= 0) result[key] = Encoding.UTF8.GetString(data, start, zero - start);
        }
        return result;
    }
}
