using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace HorizonArchive;

/// <summary>Retains only backups registered by this store, never arbitrary files in the chosen folder.</summary>
internal static class AutomaticBackupStore
{
    private sealed record Entry(string Name, string Sha256, DateTimeOffset Created);
    private sealed record Index(int Version, List<Entry> Entries);
    internal sealed record Result(string Path, int Removed, int PreservedModified);
    private static readonly Regex Name = new(@"^auto-[0-9]{8}T[0-9]{13}Z-[0-9a-f]{32}\.habackup$", RegexOptions.CultureInvariant);
    private static readonly Regex Hash = new(@"^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
    private static readonly JsonSerializerOptions Json = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 8 };

    private static string Digest(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Managed backup is a link.");
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
    }
    private static void SaveIndex(string path, Index index)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { JsonSerializer.Serialize(stream, index, Json); stream.Flush(true); }
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    private static Index LoadIndex(string path)
    {
        if (!File.Exists(path)) return new(1, new());
        var info = new FileInfo(path);
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length > 1024 * 1024) throw new InvalidDataException("Invalid automatic backup index.");
        Index index;
        try { index = JsonSerializer.Deserialize<Index>(File.ReadAllText(path), Json) ?? throw new InvalidDataException(NativeLocalization.Text("autoBackup.invalidIndex")); }
        catch (JsonException ex) { throw new InvalidDataException(NativeLocalization.Text("autoBackup.invalidIndex"), ex); }
        if (index.Version != 1 || index.Entries is null || index.Entries.Count > 5000 || index.Entries.Any(e => e is null || !Name.IsMatch(e.Name ?? "") || !Hash.IsMatch(e.Sha256 ?? "")) || index.Entries.Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != index.Entries.Count) throw new InvalidDataException(NativeLocalization.Text("autoBackup.invalidIndex"));
        return index;
    }

    internal static Result Create(string parent, int keep, StateStore.State state, AppSettings.Settings settings, string uiPreferences, Func<bool>? uiUnchanged = null)
    {
        if (keep is < 1 or > 50 || !Path.IsPathFullyQualified(parent)) throw new InvalidDataException("Invalid automatic backup settings.");
        if (File.Exists(parent)) throw new InvalidDataException(NativeLocalization.Text("autoBackup.pathIsFile"));
        string directory = Path.Combine(Path.GetFullPath(parent), "HorizonArchive Backups");
        Directory.CreateDirectory(directory);
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Automatic backup folder is a link.");
        string indexPath = Path.Combine(directory, "index.json"); var index = LoadIndex(indexPath);
        var now = DateTimeOffset.UtcNow;
        string name = "auto-" + now.ToString("yyyyMMdd'T'HHmmssfffffff'Z'", System.Globalization.CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + ".habackup";
        string target = Path.Combine(directory, name);
        ApplicationBackupOperations.Export(target, state, settings, uiPreferences, overwrite: false, liveSettings: AppSettings.Read, uiUnchanged: uiUnchanged);
        index.Entries.Add(new(name, Digest(target), now));
        SaveIndex(indexPath, index); // Never prune until the new backup is registered durably.
        int removed = 0, preserved = 0;
        var ordered = index.Entries.OrderByDescending(e => e.Created).ThenByDescending(e => e.Name, StringComparer.Ordinal).ToList();
        foreach (var old in ordered.Skip(keep))
        {
            string path = Path.Combine(directory, old.Name);
            if (!File.Exists(path)) { index.Entries.Remove(old); continue; }
            if (Digest(path) != old.Sha256) { preserved++; continue; }
            File.Delete(path); index.Entries.Remove(old); removed++;
        }
        SaveIndex(indexPath, index);
        return new(target, removed, preserved);
    }
}
