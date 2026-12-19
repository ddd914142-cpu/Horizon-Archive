using System.Buffers.Binary;
using System.IO;
using ForzaCryptoTool;
using Microsoft.Data.Sqlite;

namespace HorizonArchive;

/// <summary>Reads profile and game database copies; never writes to the original files.</summary>
internal static class GarageReader
{
    internal sealed record PurchasedPart(long GroupId, long PartId, long PricePaid);
    internal sealed record UnresolvedUpgrade(string Slot, long PartId);
    internal sealed record CarRatings(double Speed, double Handling, double Acceleration, double Launch, double Braking, double Offroad);
    internal sealed record GarageEntry(long InstanceId, long CarId, string Class, int? Pi, double? RawPi, string? Thumbnail,
        string Name, string? CatalogName, string Make, int Year, bool IsFavorite,
        IReadOnlyList<GarageMetadata.Upgrade> Upgrades, IReadOnlyList<PurchasedPart> PurchasedParts, string? TuneFileName = null, string? LiveryFileName = null, IReadOnlyList<UnresolvedUpgrade>? UnresolvedUpgrades = null, CarRatings? Ratings = null, CarRatings? StockRatings = null)
    {
        public string DisplayName => Year > 0 && Name.StartsWith($"{Year} ", StringComparison.Ordinal) ? Name[(Year.ToString().Length + 1)..] : Name;
    }

    public static IReadOnlyList<GarageEntry> Read(string profilePath, string gameRoot, IReadOnlyList<Car>? catalog = null)
    {
        byte[] source = File.ReadAllBytes(profilePath);
        if (source.Length == 0 || source.Length > 8_000_000) throw new InvalidDataException(NativeLocalization.Text("error.saveSize"));
        byte[] plaintext = Fh6Profile.Decrypt(source);
        if (!Fh6ProfilePlaintext.IsFh6Plaintext(plaintext)) throw new InvalidDataException(NativeLocalization.Text("error.saveUnsupported"));
        int offset = plaintext.AsSpan().IndexOf("SQLite format 3\0"u8);
        if (offset < 0) throw new InvalidDataException(NativeLocalization.Text("error.saveDatabaseMissing"));
        byte[] profileBytes = plaintext[offset..];
        int pageSize = BinaryPrimitives.ReadUInt16BigEndian(profileBytes.AsSpan(16, 2));
        if (pageSize == 1) pageSize = 65536;
        if (pageSize < 512 || pageSize > 65536 || profileBytes.Length % pageSize != 0)
            throw new InvalidDataException(NativeLocalization.Text("error.saveDatabaseSize"));
        BinaryPrimitives.WriteUInt32BigEndian(profileBytes.AsSpan(28, 4), (uint)(profileBytes.Length / pageSize));
        string gamePath = Path.Combine(gameRoot, "media", "Stripped", "gamedbRC.slt");
        byte[] gameBytes = Fh6GameDb.Decrypt(File.ReadAllBytes(gamePath)).Plaintext;
        string work = Path.Combine(Path.GetTempPath(), "HorizonArchive-read-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            string profileDb = Path.Combine(work, "profile.sqlite"), gameDb = Path.Combine(work, "game.sqlite");
            File.WriteAllBytes(profileDb, profileBytes);
            File.WriteAllBytes(gameDb, gameBytes);
            using var profile = Open(profileDb);
            using var game = Open(gameDb);
            using (var check = profile.CreateCommand())
            {
                check.CommandText = "PRAGMA quick_check";
                if (!string.Equals(check.ExecuteScalar()?.ToString(), "ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(NativeLocalization.Text("error.saveDatabaseCheck"));
            }
            var metadata = new GarageMetadata(game, gameRoot, catalog ?? Array.Empty<Car>());
            var purchased = new Dictionary<long, List<PurchasedPart>>();
            using (var purchaseCommand = profile.CreateCommand())
            {
                purchaseCommand.CommandText = "SELECT GarageId, UngroupedPartEnum, PartId, PricePaid FROM Career_PurchasedParts ORDER BY GarageId, UngroupedPartEnum, PartId";
                using var parts = purchaseCommand.ExecuteReader();
                while (parts.Read())
                {
                    long garage = parts.GetInt64(0);
                    if (!purchased.TryGetValue(garage, out var list)) purchased[garage] = list = new();
                    list.Add(new(parts.GetInt64(1), parts.GetInt64(2), parts.IsDBNull(3) ? 0 : parts.GetInt64(3)));
                }
            }
            using var boundsCommand = game.CreateCommand();
            boundsCommand.CommandText = "SELECT MaxPerformanceIndex, MaxDisplayPerformanceIndex, BadgeTexturePathPrefix FROM CarClasses ORDER BY MaxPerformanceIndex";
            var bounds = new List<(double Max, int Display, string Name)>();
            using (var rows = boundsCommand.ExecuteReader())
                while (rows.Read()) bounds.Add((rows.GetDouble(0), rows.GetInt32(1), rows.GetString(2).Replace("CLASS_", "")));
            using var classCommand = game.CreateCommand();
            classCommand.CommandText = "SELECT Id, BadgeTexturePathPrefix FROM CarClasses";
            var classes = new Dictionary<long, string>();
            using (var rows = classCommand.ExecuteReader())
                while (rows.Read()) classes[rows.GetInt64(0)] = rows.GetString(1).Replace("CLASS_", "");
            using var command = profile.CreateCommand();
            command.CommandText = "SELECT * FROM Career_Garage ORDER BY Id";
            using var reader = command.ExecuteReader();
            var columns = Enumerable.Range(0, reader.FieldCount).ToDictionary(reader.GetName, StringComparer.OrdinalIgnoreCase);
            int idColumn = columns["Id"], carColumn = columns["CarId"], classColumn = columns["ClassID"], piColumn = columns["PerformanceIndex"], thumbnailColumn = columns["Thumbnail"];
            var result = new List<GarageEntry>();
            while (reader.Read())
            {
                long garageId = reader.GetInt64(idColumn), carId = reader.GetInt64(carColumn);
                string cls = classes.GetValueOrDefault(reader.GetInt64(classColumn), "?");
                double? raw = reader.IsDBNull(piColumn) ? null : reader.GetDouble(piColumn);
                var upgrades = new List<GarageMetadata.Upgrade>();
                var unresolved = new List<UnresolvedUpgrade>();
                foreach (string field in GarageMetadata.UpgradeTables.Keys)
                {
                    if (!columns.TryGetValue(field, out int col) || reader.IsDBNull(col)) continue;
                    object value = reader.GetValue(col);
                    if (value is not long id || id <= 0) continue;
                    var (upgrade, isUnresolved) = metadata.FindUpgrade(field, id);
                    if (upgrade is not null) upgrades.Add(upgrade);
                    else if (isUnresolved) unresolved.Add(new(field, id));
                }
                long WheelId(string field) => columns.TryGetValue(field, out int col) && !reader.IsDBNull(col) && reader.GetValue(col) is long id && id > 0 ? id : 0;
                long frontWheel = WheelId("WheelStyle"), rearWheel = WheelId("WheelStyleRear");
                void AddWheel(string slot, long id)
                {
                    if (id <= 0) return;
                    var (wheel, missing) = metadata.FindWheel(slot, id);
                    if (wheel is not null) upgrades.Add(wheel);
                    else if (missing) unresolved.Add(new(slot, id));
                }
                if (frontWheel == rearWheel) AddWheel("WheelStyle", frontWheel);
                else { AddWheel("WheelStyleFront", frontWheel); AddWheel("WheelStyleRear", rearWheel); }
                var info = metadata.FindCar(carId);
                bool favorite = columns.TryGetValue("IsFavorite", out int favoriteCol) && !reader.IsDBNull(favoriteCol) && Convert.ToInt64(reader.GetValue(favoriteCol)) != 0;
                string? OptionalText(string field) => columns.TryGetValue(field, out int col) && !reader.IsDBNull(col) && reader.GetValue(col) is string value && value.Length > 0 ? value : null;
                double? Rating(string field) => columns.TryGetValue(field, out int col) && !reader.IsDBNull(col) ? Convert.ToDouble(reader.GetValue(col), System.Globalization.CultureInfo.InvariantCulture) : null;
                var ratingValues = new[] { Rating("SpeedRating"), Rating("HandlingRating"), Rating("AccelerationRating"), Rating("LaunchRating"), Rating("BrakingRating"), Rating("OffroadRating") };
                CarRatings? ratings = ratingValues.All(x => x.HasValue && double.IsFinite(x.Value) && x.Value >= 0 && x.Value <= 10)
                    ? new(ratingValues[0]!.Value, ratingValues[1]!.Value, ratingValues[2]!.Value, ratingValues[3]!.Value, ratingValues[4]!.Value, ratingValues[5]!.Value) : null;
                result.Add(new(garageId, carId, cls, DisplayPi(raw, cls, bounds), raw,
                    reader.IsDBNull(thumbnailColumn) ? null : reader.GetString(thumbnailColumn),
                    info?.Name ?? $"Неизвестная машина (CarId {carId})", info?.CatalogName, info?.Make ?? "", info?.Year ?? 0,
                    favorite, upgrades, purchased.GetValueOrDefault(garageId) ?? new(), OptionalText("TuneFileName"), OptionalText("LiveryFileName"), unresolved, ratings, info?.StockRatings));
            }
            return result;
        }
        finally
        {
            try { Directory.Delete(work, true); }
            catch (IOException) { /* Temporary copies can be removed by Windows later. */ }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static SqliteConnection Open(string path)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        return db;
    }

    /// <summary>
    /// Adds optional language metadata to previously imported entries using only a copy of GameDB.
    /// It does not open the game save or change existing names, IDs, installed parts, or state on disk.
    /// Missing/changed definitions are left untouched rather than guessed.
    /// </summary>
    internal static IReadOnlyList<GarageEntry> EnrichUpgradeLocalization(
        IReadOnlyList<GarageEntry> entries, string gameRoot, IReadOnlyList<Car> catalog)
    {
        string gamePath = Path.Combine(gameRoot, "media", "Stripped", "gamedbRC.slt");
        byte[] gameBytes = Fh6GameDb.Decrypt(File.ReadAllBytes(gamePath)).Plaintext;
        string work = Path.Combine(Path.GetTempPath(), "HorizonArchive-localization-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            string gameDb = Path.Combine(work, "game.sqlite");
            File.WriteAllBytes(gameDb, gameBytes);
            using var game = Open(gameDb);
            var metadata = new GarageMetadata(game, gameRoot, catalog);
            return entries.Select(entry => entry with
            {
                Upgrades = entry.Upgrades.Select(part =>
                {
                    var found = part.Slot is "WheelStyle" or "WheelStyleFront" or "WheelStyleRear"
                        ? metadata.FindWheel(part.Slot, part.PartId)
                        : metadata.FindUpgrade(part.Slot, part.PartId);
                    var resolved = found.Upgrade;
                    return resolved is null ? part : part with
                    {
                        NameEnglish = resolved.NameEnglish ?? part.NameEnglish,
                        CategoryEnglish = resolved.CategoryEnglish ?? part.CategoryEnglish,
                        NameKey = resolved.NameKey ?? part.NameKey,
                        CategoryKey = resolved.CategoryKey ?? part.CategoryKey,
                        LengthMillimeters = part.LengthMillimeters ?? resolved.LengthMillimeters
                    };
                }).ToList()
            }).ToList();
        }
        finally
        {
            try { Directory.Delete(work, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal static Dictionary<string, long> CatalogCarIds(string gameRoot, IReadOnlyList<Car> catalog) =>
        CatalogNamesById(gameRoot, catalog).GroupBy(pair => pair.Value, StringComparer.Ordinal)
            .Where(group => group.Select(pair => pair.Key).Distinct().Count() == 1)
            .ToDictionary(group => group.Key, group => group.First().Key, StringComparer.Ordinal);

    internal static Dictionary<string, long> CatalogPricesByName(string gameRoot, IReadOnlyList<Car> catalog)
    {
        string gamePath = Path.Combine(gameRoot, "media", "Stripped", "gamedbRC.slt");
        byte[] gameBytes = Fh6GameDb.Decrypt(File.ReadAllBytes(gamePath)).Plaintext;
        string work = Path.Combine(Path.GetTempPath(), "HorizonArchive-prices-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            string gameDb = Path.Combine(work, "game.sqlite");
            File.WriteAllBytes(gameDb, gameBytes);
            using var game = Open(gameDb);
            var metadata = new GarageMetadata(game, gameRoot, catalog);
            var prices = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var group in metadata.AllCars().Where(c => c.CatalogName is not null).GroupBy(c => c.CatalogName!, StringComparer.Ordinal))
            {
                var candidates = group.ToArray();
                // The initial-drive version has the same localized catalogue name but a different ID and value.
                var chosen = candidates.Length == 1 ? candidates[0]
                    : group.Key == "2025 GR GT (Prototype)" ? candidates.SingleOrDefault(c => c.Id == 4221)
                    : null;
                if (chosen?.BaseCost is > 0) prices[group.Key] = chosen.BaseCost.Value;
            }
            return prices;
        }
        finally
        {
            try { Directory.Delete(work, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal static Dictionary<long, string> CatalogNamesById(string gameRoot, IReadOnlyList<Car> catalog)
    {
        string gamePath = Path.Combine(gameRoot, "media", "Stripped", "gamedbRC.slt");
        byte[] gameBytes = Fh6GameDb.Decrypt(File.ReadAllBytes(gamePath)).Plaintext;
        string work = Path.Combine(Path.GetTempPath(), "HorizonArchive-catalog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            string gameDb = Path.Combine(work, "game.sqlite");
            File.WriteAllBytes(gameDb, gameBytes);
            using var game = Open(gameDb);
            var metadata = new GarageMetadata(game, gameRoot, catalog);
            return metadata.AllCars().Where(c => c.CatalogName is not null)
                .ToDictionary(c => c.Id, c => c.CatalogName!);
        }
        finally
        {
            try { Directory.Delete(work, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static int? DisplayPi(double? raw, string cls, List<(double Max, int Display, string Name)> bounds)
    {
        if (raw is null || !double.IsFinite(raw.Value)) return null;
        if (cls == "X") return 999;
        double low = 0;
        int shown = 100;
        foreach (var bound in bounds)
        {
            if (bound.Max <= low) throw new InvalidDataException(NativeLocalization.Text("error.classBounds"));
            if (raw <= bound.Max) return Math.Clamp((int)Math.Ceiling(shown + (raw.Value - low) * (bound.Display - shown) / (bound.Max - low)), 100, 999);
            low = bound.Max;
            shown = bound.Display;
        }
        return 999;
    }
}
