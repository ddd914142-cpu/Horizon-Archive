using System.IO;
using System.Text.Json;

namespace HorizonArchive;

internal static class StateStore
{
    internal sealed record State(int Version, DateTimeOffset SavedAt, List<string> Owned, List<GarageReader.GarageEntry> Garage, Dictionary<string, bool>? Overrides = null);
    private static readonly string Folder = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive");
    private static readonly string StatePath = Path.Combine(Folder, "state.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };
    private sealed record Backup(string Format, int Version, State State);

    internal static string ExportBackup(State state) => JsonSerializer.Serialize(new Backup("HorizonArchiveBackup", 1, state), new JsonSerializerOptions { WriteIndented = true });
    internal static State ImportBackup(string json)
    {
        var backup = JsonSerializer.Deserialize<Backup>(json, Options) ?? throw new InvalidDataException(NativeLocalization.Text("error.backupEmpty"));
        if (backup.Format != "HorizonArchiveBackup" || backup.Version != 1 || backup.State is null) throw new InvalidDataException(NativeLocalization.Text("error.backupFormat"));
        Validate(backup.State);
        if (backup.State.Version != 2) throw new InvalidDataException(NativeLocalization.Text("error.backupVersion"));
        return backup.State;
    }

    private static void Validate(State state)
    {
        if ((state.Version != 1 && state.Version != 2) || state.Owned is null || state.Garage is null || (state.Version == 2 && state.Overrides is null) ||
            state.Owned.Any(string.IsNullOrWhiteSpace) || state.Garage.Any(x => x is null || x.Upgrades is null || x.PurchasedParts is null))
            throw new InvalidDataException(NativeLocalization.Text("error.stateInvalid"));
    }

    internal static State? Load()
    {
        if (!File.Exists(StatePath)) return null;
        var state = JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath), Options) ?? throw new InvalidDataException(NativeLocalization.Text("error.stateEmpty"));
        Validate(state);
        return state;
    }

    // Prepare and persist the replacement before exposing it as the live garage.
    // The injected writer permits exercising disk failures without touching user data.
    internal static List<GarageReader.GarageEntry> CommitGarage(
        IReadOnlyList<GarageReader.GarageEntry> imported,
        Dictionary<string, bool> overrides,
        Action<State>? writer = null)
    {
        var next = imported.ToList();
        var owned = next.Where(x => x.CatalogName is not null).Select(x => x.CatalogName!).ToHashSet(StringComparer.Ordinal);
        foreach (var pair in overrides) { if (pair.Value) owned.Add(pair.Key); else owned.Remove(pair.Key); }
        var state = new State(2, DateTimeOffset.Now, owned.ToList(), next, new Dictionary<string, bool>(overrides, StringComparer.Ordinal));
        Validate(state);
        (writer ?? Save)(state);
        return next;
    }

    internal static void Save(State state)
    {
        Directory.CreateDirectory(Folder);
        string temp = Path.Combine(Folder, $"state-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(state, Options));
            if (File.Exists(StatePath)) File.Replace(temp, StatePath, null);
            else File.Move(temp, StatePath);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
