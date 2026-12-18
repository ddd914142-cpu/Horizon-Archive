using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HorizonArchive;

/// <summary>Journaled replacement of explicitly allowed application data files.</summary>
internal static class BackupRestoreTransaction
{
    internal sealed record Item(string Target, string? OriginalFile, string? OriginalHash, string? NewHash, long NewLength);
    internal sealed record Journal(string Format, int Version, string Phase, List<Item> Items);
    private static readonly Regex Hash = new(@"^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
    private static readonly Regex BackupName = new(@"^[0-9a-f]{32}\.old$", RegexOptions.CultureInvariant);

    private static string DirectoryPath(string path, bool empty = false)
    {
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (!Directory.Exists(full) || (File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0 || empty && Directory.EnumerateFileSystemEntries(full).Any())
            throw new InvalidDataException("Invalid or nonempty restore directory.");
        return full;
    }
    private static bool AllowedTarget(string value) => value is "state.json" or "settings.json" or "custom-themes.json" or "backgrounds.json" or "catalog.json" or "ui-preferences.pending.json" ||
        value.StartsWith("background-assets/", StringComparison.Ordinal) && ApplicationBackup.IsAllowedName("media/" + value[18..]) ||
        value.StartsWith("locales/", StringComparison.Ordinal) && ApplicationBackup.IsAllowedName(value);
    private static string TargetPath(string root, string relative, bool createParent)
    {
        if (!AllowedTarget(relative)) throw new InvalidDataException("Unsupported restore target.");
        string[] parts = relative.Split('/'); string parent = root;
        if (parts.Length == 2)
        {
            parent = Path.Combine(root, parts[0]);
            if (createParent && !Directory.Exists(parent)) Directory.CreateDirectory(parent);
            if (Directory.Exists(parent) && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Restore target directory is a link.");
        }
        string path = Path.Combine(parent, parts[^1]);
        if (Directory.Exists(path) || File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Restore target is not a regular file.");
        return path;
    }
    private static string CopyChecked(string source, string destination, long limit, string? expectedHash = null, long? expectedLength = null)
    {
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Restore source is a link.");
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); byte[] block = new byte[81920]; long length = 0;
        for (int n; (n = input.Read(block, 0, block.Length)) != 0;)
        { length += n; if (length > limit) throw new InvalidDataException("Restore file exceeds size limit."); hash.AppendData(block, 0, n); output.Write(block, 0, n); }
        output.Flush(true); string result = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        if (expectedHash is not null && (result != expectedHash || expectedLength.HasValue && length != expectedLength.Value)) throw new InvalidDataException("Restore staging file changed.");
        return result;
    }
    private static long LimitFor(string target) => target.StartsWith("background-assets/", StringComparison.Ordinal) ? long.MaxValue : 64L * 1024 * 1024;
    private static string FileHash(string path)
    {
        var info = new FileInfo(path);
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Invalid restore file.");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
    private static void WriteJournal(string path, Journal journal, bool create)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(journal);
        if (bytes.Length > 64 * 1024 * 1024) throw new InvalidDataException("Restore journal is too large.");
        string temporary = create ? path : path + ".new-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { stream.Write(bytes); stream.Flush(true); }
            if (!create) File.Replace(temporary, path, null);
        }
        finally { if (!create && File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static void Apply(ApplicationBackupPreparation.Prepared prepared, string stagingDirectory, string destinationDirectory, string recoveryDirectory, Action<int>? afterReplace = null)
    {
        string stage = DirectoryPath(stagingDirectory), root = DirectoryPath(destinationDirectory), recovery = DirectoryPath(recoveryDirectory, empty: true);
        if (string.Equals(stage, root, StringComparison.OrdinalIgnoreCase) || string.Equals(stage, recovery, StringComparison.OrdinalIgnoreCase) || string.Equals(root, recovery, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Restore directories must be distinct.");
        if ((prepared.UiPreferences is not null) != prepared.Files.Any(f => f.RelativeTarget == "ui-preferences.pending.json")) throw new InvalidDataException("Inconsistent UI preferences restore.");
        var deletions = prepared.Deletions ?? Array.Empty<string>();
        if (prepared.Files.Count < 4) throw new InvalidDataException("Invalid restore file count.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var items = new List<Item>(); var snapshots = new List<string>(); string journalPath = Path.Combine(recovery, "journal.json");
        foreach (var file in prepared.Files)
        {
            if (!AllowedTarget(file.RelativeTarget) || !seen.Add(file.RelativeTarget) || !Hash.IsMatch(file.Sha256) || file.Length < 0 || file.Length > LimitFor(file.RelativeTarget) || !string.Equals(Path.GetDirectoryName(Path.GetFullPath(file.StagedPath)), stage, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid staged restore file.");
        }
        foreach (string target in deletions)
            if (!AllowedTarget(target) || !seen.Add(target) || target is not ("catalog.json" or "ui-preferences.pending.json") && !target.StartsWith("locales/", StringComparison.Ordinal)) throw new InvalidDataException("Invalid restore deletion.");
        if (new[] { "state.json", "settings.json", "custom-themes.json", "backgrounds.json" }.Any(name => !seen.Contains(name))) throw new InvalidDataException("Incomplete staged restore.");
        try
        {
            foreach (var file in prepared.Files)
            {
                string target = TargetPath(root, file.RelativeTarget, false);
                if (File.Exists(target))
                {
                    string name = Guid.NewGuid().ToString("N") + ".old";
                    string originalPath = Path.Combine(recovery, name); snapshots.Add(originalPath);
                    string originalHash = CopyChecked(target, originalPath, LimitFor(file.RelativeTarget));
                    items.Add(new(file.RelativeTarget, name, originalHash, file.Sha256, file.Length));
                }
                else items.Add(new(file.RelativeTarget, null, null, file.Sha256, file.Length));
            }
            foreach (string relative in deletions)
            {
                string target = TargetPath(root, relative, false);
                if (!File.Exists(target)) throw new IOException("Restore target disappeared during preparation.");
                string name = Guid.NewGuid().ToString("N") + ".old";
                string originalPath = Path.Combine(recovery, name); snapshots.Add(originalPath);
                string originalHash = CopyChecked(target, originalPath, 64L * 1024 * 1024);
                items.Add(new(relative, name, originalHash, null, 0));
            }
            WriteJournal(journalPath, new("HorizonArchiveRestore", 1, "prepared", items), create: true);
        }
        catch
        {
            foreach (string snapshot in snapshots) { try { File.Delete(snapshot); } catch (IOException) { } }
            try { File.Delete(journalPath); } catch (IOException) { }
            throw;
        }
        try
        {
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i]; string target = TargetPath(root, item.Target, true);
                if (item.OriginalHash is null ? File.Exists(target) : !File.Exists(target) || FileHash(target) != item.OriginalHash) throw new IOException("Restore target changed during preparation.");
                if (item.NewHash is null) { File.Delete(target); afterReplace?.Invoke(i); continue; }
                string temp = Path.Combine(Path.GetDirectoryName(target)!, ".horizon-restore-" + Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    CopyChecked(prepared.Files[i].StagedPath, temp, LimitFor(item.Target), item.NewHash, item.NewLength);
                    if (item.OriginalHash is null) File.Move(temp, target); else File.Replace(temp, target, null);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                afterReplace?.Invoke(i);
            }
            WriteJournal(journalPath, new("HorizonArchiveRestore", 1, "committed", items), create: false);
        }
        catch (Exception failure)
        {
            try { Recover(root, recovery); }
            catch (Exception rollback) { throw new AggregateException("Restore failed and needs recovery; journal retained.", failure, rollback); }
            throw;
        }
    }

    internal static bool Recover(string destinationDirectory, string recoveryDirectory)
    {
        string root = DirectoryPath(destinationDirectory), recovery = DirectoryPath(recoveryDirectory), journalPath = Path.Combine(recovery, "journal.json");
        var info = new FileInfo(journalPath); if (!info.Exists || info.Length > 64 * 1024 * 1024 || (info.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Invalid restore journal.");
        var journal = JsonSerializer.Deserialize<Journal>(File.ReadAllText(journalPath)) ?? throw new InvalidDataException("Empty restore journal.");
        if (journal.Format != "HorizonArchiveRestore" || journal.Version != 1 || journal.Phase is not ("prepared" or "committed" or "rolledback") || journal.Items is null || journal.Items.Count < 4) throw new InvalidDataException("Unsupported restore journal.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var originalFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in journal.Items)
        {
            if (item is null || !AllowedTarget(item.Target) || !seen.Add(item.Target) || (item.NewHash is null ? item.OriginalHash is null || item.NewLength != 0 || item.Target is not ("catalog.json" or "ui-preferences.pending.json") && !item.Target.StartsWith("locales/", StringComparison.Ordinal) : !Hash.IsMatch(item.NewHash)) || item.NewLength < 0 || item.NewLength > LimitFor(item.Target) || (item.OriginalHash is null) != (item.OriginalFile is null)) throw new InvalidDataException("Invalid restore journal entry.");
            _ = TargetPath(root, item.Target, false);
            if (item.OriginalFile is not null && (!BackupName.IsMatch(item.OriginalFile) || !originalFiles.Add(item.OriginalFile) || !Hash.IsMatch(item.OriginalHash!) || !File.Exists(Path.Combine(recovery, item.OriginalFile)) || FileHash(Path.Combine(recovery, item.OriginalFile)) != item.OriginalHash)) throw new InvalidDataException("Invalid original restore copy.");
        }
        if (journal.Phase is "committed" or "rolledback") return false;
        foreach (var item in journal.Items)
        {
            string target = TargetPath(root, item.Target, false); bool exists = File.Exists(target);
            string? actual = exists ? FileHash(target) : null;
            if (actual == item.OriginalHash) continue;
            if (actual != item.NewHash) throw new IOException("Restore target changed; original copies retained for recovery.");
        }
        foreach (var item in journal.Items)
        {
            string target = TargetPath(root, item.Target, true); string? actual = File.Exists(target) ? FileHash(target) : null;
            if (actual == item.OriginalHash) continue;
            if (actual != item.NewHash) throw new IOException("Restore target changed; original copies retained for recovery.");
            if (item.OriginalFile is null) { File.Delete(target); continue; }
            string temp = Path.Combine(Path.GetDirectoryName(target)!, ".horizon-rollback-" + Guid.NewGuid().ToString("N") + ".tmp");
            try { CopyChecked(Path.Combine(recovery, item.OriginalFile), temp, LimitFor(item.Target), item.OriginalHash); if (File.Exists(target)) File.Replace(temp, target, null); else File.Move(temp, target); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        WriteJournal(journalPath, journal with { Phase = "rolledback" }, create: false);
        return true;
    }
}
