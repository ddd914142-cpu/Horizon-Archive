using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HorizonArchive;

/// <summary>Stages verified replacement files; never writes to the live data directory.</summary>
internal static class ApplicationBackupPreparation
{
    internal sealed record StagedFile(string RelativeTarget, string StagedPath, long Length, string Sha256);
    internal sealed record Prepared(ApplicationBackupInspection.Result Inspection, IReadOnlyList<StagedFile> Files, string? UiPreferences, IReadOnlyList<string>? Deletions = null);
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static Prepared Prepare(Stream input, AppSettings.Settings current, string stagingDirectory)
    {
        string directory = Path.GetFullPath(stagingDirectory);
        if (!Directory.Exists(directory) || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0 || Directory.EnumerateFileSystemEntries(directory).Any())
            throw new InvalidDataException("Staging directory must be empty and not a link.");
        long start = input.CanSeek ? input.Position : throw new InvalidDataException("Backup stream must be seekable.");
        var inspection = ApplicationBackupInspection.Inspect(input, current);
        input.Position = start;
        var files = new List<StagedFile>(); var created = new List<string>();
        try
        {
            using var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
            void Stage(string target, Stream source, long? expectedLength = null, string? expectedHash = null)
            {
                string path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".part");
                using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None); created.Add(path);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); byte[] chunk = new byte[81920]; long length = 0;
                for (int count; (count = source.Read(chunk, 0, chunk.Length)) != 0;)
                {
                    length += count;
                    if ((!target.StartsWith("background-assets/", StringComparison.Ordinal) && length > 64L * 1024 * 1024) || (expectedLength.HasValue && length > expectedLength.Value)) throw new InvalidDataException("Staged backup entry exceeds expected size.");
                    hash.AppendData(chunk, 0, count); output.Write(chunk, 0, count);
                }
                output.Flush(true); string actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
                if (expectedLength.HasValue && (length != expectedLength.Value || !string.Equals(actual, expectedHash, StringComparison.Ordinal))) throw new InvalidDataException("Backup changed while preparing restore.");
                files.Add(new(target, path, length, actual));
            }
            void Generated(string target, byte[] bytes) { using var data = new MemoryStream(bytes, writable: false); Stage(target, data); }
            Generated("state.json", JsonSerializer.SerializeToUtf8Bytes(inspection.Garage));
            Generated("settings.json", JsonSerializer.SerializeToUtf8Bytes(inspection.Settings));
            string? ui = null;
            foreach (var item in inspection.Manifest.Entries)
            {
                if (item.Name is "garage.json" or "settings.json") continue;
                var entry = zip.GetEntry(item.Name) ?? throw new InvalidDataException("Backup entry disappeared.");
                using var data = entry.Open();
                if (item.Name == "ui-preferences.json")
                {
                    using var temp = new MemoryStream(); byte[] block = new byte[8192];
                    for (int count; (count = data.Read(block, 0, block.Length)) != 0;) { if (temp.Length + count > 1024 * 1024) throw new InvalidDataException("UI preferences exceed limit."); temp.Write(block, 0, count); }
                    byte[] bytes = temp.ToArray(); string hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                    if (bytes.LongLength != item.Length || hash != item.Sha256) throw new InvalidDataException("Backup changed while preparing restore.");
                    ui = StrictUtf8.GetString(bytes);
                    UiPreferenceBackup.Validate(ui);
                    Generated("ui-preferences.pending.json", bytes);
                    continue;
                }
                string target = item.Name switch
                {
                    "themes.json" => "custom-themes.json",
                    "backgrounds.json" => "backgrounds.json",
                    "catalog.json" => "catalog.json",
                    _ when item.Name.StartsWith("media/", StringComparison.Ordinal) => "background-assets/" + item.Name[6..],
                    _ when item.Name.StartsWith("locales/", StringComparison.Ordinal) => item.Name,
                    _ => throw new InvalidDataException("Unsupported restore entry.")
                };
                Stage(target, data, item.Length, item.Sha256);
            }
            // Early full backups may omit WebView preferences; restore their safe defaults.
            if (ui is null) { ui = "{\"version\":1}"; Generated("ui-preferences.pending.json", Encoding.UTF8.GetBytes(ui)); }
            return new(inspection, files, ui);
        }
        catch
        {
            foreach (string path in created) { try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            throw;
        }
    }
}
