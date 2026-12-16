using System.IO;
using System.Text.RegularExpressions;
using ForzaCryptoTool;
using Microsoft.Win32;

namespace HorizonArchive;

/// <summary>Read-only discovery of supported FH6 profiles and installed game data.</summary>
internal static class GarageDiscovery
{
    internal sealed record SaveCandidate(string Path, string Source, DateTime Modified, bool Recommended);

    public static IReadOnlyList<SaveCandidate> FindProfiles()
    {
        string? selected = AppSettings.ReadOrDefault().ProfilePath;
        if (selected is not null)
        {
            var candidate = InspectSelected(selected);
            return candidate is null ? Array.Empty<SaveCandidate>() : new[] { candidate };
        }
        var matches = new List<SaveCandidate>();
        foreach (var candidate in SaveLocator.FindCandidates())
        {
            if (candidate.Flavour == SaveLocator.SaveFlavour.Fh5 || candidate.Size <= 0 || candidate.Size > 8_000_000) continue;
            try
            {
                byte[] plaintext = Fh6Profile.Decrypt(File.ReadAllBytes(candidate.Path));
                if (Fh6ProfilePlaintext.IsFh6Plaintext(plaintext))
                    matches.Add(new(candidate.Path, candidate.Source, candidate.Modified, candidate.Recommended));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Security.Cryptography.CryptographicException)
            {
                // Other games share PGS storage; reject inputs that do not decrypt as FH6.
            }
        }
        return matches;
    }

    internal static SaveCandidate? InspectSelected(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length <= 0 || file.Length > 8_000_000) return null;
            byte[] plaintext = Fh6Profile.Decrypt(File.ReadAllBytes(file.FullName));
            return Fh6ProfilePlaintext.IsFh6Plaintext(plaintext)
                ? new(file.FullName, NativeLocalization.Text("native.selectedProfile"), file.LastWriteTime, true) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Security.Cryptography.CryptographicException or ArgumentException or NotSupportedException)
        { return null; }
    }

    public static string FindGameRoot()
    {
        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var directRoots = new List<string>();
        string? selected = AppSettings.GameDirectory();
        if (!string.IsNullOrWhiteSpace(selected)) directRoots.Add(selected);
        string? configured = Environment.GetEnvironmentVariable("FH6_GAME_DIR");
        if (!string.IsNullOrWhiteSpace(configured)) directRoots.Add(configured);
        foreach (string key in new[] { "ProgramFiles(x86)", "ProgramFiles", "LOCALAPPDATA" })
        {
            string? value = Environment.GetEnvironmentVariable(key);
            if (!string.IsNullOrWhiteSpace(value)) { libraries.Add(Path.Combine(value, "Steam")); libraries.Add(Path.Combine(value, "Programs", "Steam")); }
        }
        foreach (var (hive, key, name) in new[] {
            (Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
            (Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath") })
        {
            try { using var reg = hive.OpenSubKey(key); if (reg?.GetValue(name) is string path) libraries.Add(path.Replace('/', '\\')); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
        {
            libraries.Add(Path.Combine(drive.Name, "Steam"));
            libraries.Add(Path.Combine(drive.Name, "SteamLibrary"));
            directRoots.Add(Path.Combine(drive.Name, "XboxGames", "Forza Horizon 6"));
        }
        foreach (string root in libraries.ToArray())
        {
            string file = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            try
            {
                string text = File.ReadAllText(file);
                foreach (Match m in Regex.Matches(text, "\\\"path\\\"\\s+\\\"((?:\\\\\\\\.|[^\\\"])*)\\\""))
                    libraries.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        foreach (string library in libraries)
        {
            directRoots.Add(Path.Combine(library, "steamapps", "common", "Forza Horizon 6"));
            directRoots.Add(Path.Combine(library, "steamapps", "common", "ForzaHorizon6"));
        }
        foreach (string root in directRoots)
            if (ValidGameRoot(root) is { } candidate) return candidate;
        throw new FileNotFoundException(NativeLocalization.Text("error.gameNotFound"));
    }

    internal static string? ValidGameRoot(string root)
    {
        foreach (string candidate in new[] { root, Path.Combine(root, "Content") })
            if (File.Exists(Path.Combine(candidate, "media", "Stripped", "gamedbRC.slt")) &&
                File.Exists(Path.Combine(candidate, "media", "Stripped", "StringTables", "EN.zip"))) return Path.GetFullPath(candidate);
        return null;
    }
}
