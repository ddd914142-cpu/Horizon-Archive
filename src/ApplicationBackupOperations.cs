using System.IO;
using System.Security.Cryptography;

namespace HorizonArchive;

/// <summary>Coordinates verified backup files and journaled application restore.</summary>
internal static class ApplicationBackupOperations
{
    internal static void Export(string destination, StateStore.State state, AppSettings.Settings settings, string uiPreferences, bool overwrite = true, Func<AppSettings.Settings>? liveSettings = null, Action? afterArchiveWritten = null, Func<bool>? uiUnchanged = null)
    {
        string target = Path.GetFullPath(destination);
        string parent = Path.GetDirectoryName(target) ?? throw new InvalidDataException("Invalid backup destination.");
        string temporary = Path.Combine(parent, ".horizon-backup-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            var inputs = ApplicationBackupSource.Collect(state, settings, uiPreferences);
            ApplicationBackup.Manifest manifest;
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                manifest = ApplicationBackup.Write(output, inputs); output.Flush(true); output.Position = 0;
                _ = ApplicationBackupInspection.Inspect(output, settings);
            }
            afterArchiveWritten?.Invoke();
            if (liveSettings is not null && SettingsTransfer.Export(liveSettings()) != SettingsTransfer.Export(settings)) throw new IOException("Settings changed while creating the backup.");
            var current = ApplicationBackupSource.Collect(state, settings, uiPreferences);
            var entries = manifest.Entries.ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase);
            if (current.Count != entries.Count || current.Any(input => !entries.ContainsKey(input.Name))) throw new IOException("Backup sources changed while creating the backup.");
            foreach (var input in current)
            {
                var expectedEntry = entries[input.Name]; using var stream = input.Open();
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); byte[] block = new byte[81920]; long length = 0;
                for (int n; (n = stream.Read(block, 0, block.Length)) != 0;)
                { length += n; if (length > expectedEntry.Length) throw new IOException("Backup source changed while creating the backup."); hash.AppendData(block, 0, n); }
                if (length != expectedEntry.Length || Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant() != expectedEntry.Sha256) throw new IOException("Backup source changed while creating the backup.");
            }
            if (uiUnchanged is not null && !uiUnchanged()) throw new IOException("Interface preferences changed while creating the backup.");
            File.Move(temporary, target, overwrite);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static ApplicationBackupPreparation.Prepared PrepareRestore(Stream archive, AppSettings.Settings settings, string stage)
        => ApplicationBackupPreparation.Prepare(archive, settings, stage);

    // Both directories must be created specifically for this operation and must be empty.
    internal static void CommitRestore(ApplicationBackupPreparation.Prepared prepared, string stage, string root, string recovery)
    {
        string expected = Path.Combine(Path.GetFullPath(root), RestoreStartupRecovery.DirectoryName);
        if (!string.Equals(Path.GetFullPath(recovery), expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Restore recovery directory is not the application-owned location.");
        var existingTargets = prepared.Files.Select(f => f.RelativeTarget).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var deletions = new List<string>();
        foreach (string name in new[] { "catalog.json", "ui-preferences.pending.json" })
            if (!existingTargets.Contains(name) && File.Exists(Path.Combine(root, name))) deletions.Add(name);
        string localeDirectory = Path.Combine(root, "locales");
        if (Directory.Exists(localeDirectory))
        {
            if ((File.GetAttributes(localeDirectory) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Locale directory is a link.");
            foreach (string file in Directory.EnumerateFiles(localeDirectory, "*.json", SearchOption.TopDirectoryOnly))
            {
                string target = "locales/" + Path.GetFileName(file);
                if (ApplicationBackup.IsAllowedName(target) && !existingTargets.Contains(target)) deletions.Add(target);
            }
        }
        BackupRestoreTransaction.Apply(prepared with { Deletions = deletions }, stage, root, recovery);
    }
}
