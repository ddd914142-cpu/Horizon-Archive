using System.IO;
using System.Text.RegularExpressions;

namespace HorizonArchive;

/// <summary>Recovers the one application-owned restore transaction before reading application state.</summary>
internal static class RestoreStartupRecovery
{
    internal const string DirectoryName = "restore-recovery";
    private static readonly Regex ManagedFile = new(@"^(?:journal\.json(?:\.new-[0-9a-f]{32})?|[0-9a-f]{32}\.old)$", RegexOptions.CultureInvariant);
    internal static bool RecoverIfNeeded(string dataDirectory)
    {
        string root = Path.GetFullPath(dataDirectory);
        if (!Directory.Exists(root)) return false;
        string recovery = Path.Combine(root, DirectoryName);
        if (!Directory.Exists(recovery)) return false;
        if ((File.GetAttributes(recovery) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Restore recovery directory is a link.");
        if (!File.Exists(Path.Combine(recovery, "journal.json"))) return false;
        return BackupRestoreTransaction.Recover(root, recovery);
    }

    // Preserve completed or interrupted preparation journals without moving unknown files.
    internal static string PrepareSlot(string dataDirectory)
    {
        string root = Path.GetFullPath(dataDirectory);
        Directory.CreateDirectory(root);
        string recovery = Path.Combine(root, DirectoryName);
        if (Directory.Exists(recovery))
        {
            if ((File.GetAttributes(recovery) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Restore recovery directory is a link.");
            foreach (string entry in Directory.EnumerateFileSystemEntries(recovery))
                if (!File.Exists(entry) || (File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0 || !ManagedFile.IsMatch(Path.GetFileName(entry))) throw new InvalidDataException("Restore recovery directory contains unknown data.");
            if (File.Exists(Path.Combine(recovery, "journal.json"))) _ = BackupRestoreTransaction.Recover(root, recovery);
            if (Directory.EnumerateFileSystemEntries(recovery).Any())
                Directory.Move(recovery, Path.Combine(root, "restore-history-" + Guid.NewGuid().ToString("N")));
        }
        Directory.CreateDirectory(recovery);
        return recovery;
    }
}
