using System.IO;
using System.Text.Json;

namespace HorizonArchive;

/// <summary>Minimal operational events; never records exception messages or data paths.</summary>
internal static class DiagnosticLog
{
    private static readonly object Gate = new();
    private static readonly HashSet<string> Operations = new(StringComparer.Ordinal)
    { "startup", "startup-recovery", "automatic-backup", "catalog-update", "watch-garage", "backup-export", "backup-import", "settings", "cache", "window-placement", "other" };
    private static readonly HashSet<string> StartupStages = new(StringComparer.Ordinal)
    { "load-data", "create-webview-environment", "initialize-webview", "configure-webview", "bootstrap", "navigation" };

    internal static string EnsureDirectory(string dataDirectory)
    {
        string path = Path.Combine(Path.GetFullPath(dataDirectory), "logs");
        Directory.CreateDirectory(path);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Log directory is a link.");
        return path;
    }

    internal static void Write(string dataDirectory, string operation, Exception error, string? stage = null, int? navigationError = null)
    {
        try
        {
            if (!Operations.Contains(operation)) operation = "other";
            string type = error.GetType().Name;
            if (type.Length > 120 || type.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch != '_')) type = "Exception";
            DateTimeOffset now = DateTimeOffset.UtcNow;
            if (operation != "startup" || stage is null || !StartupStages.Contains(stage)) stage = null;
            if (stage != "navigation") navigationError = null;
            string line = JsonSerializer.Serialize(new { time = now, operation, stage, errorType = type,
                hresult = $"0x{unchecked((uint)error.HResult):X8}", navigationError,
                appVersion = typeof(DiagnosticLog).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                    .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion,
                osVersion = Environment.OSVersion.Version.ToString(), runtimeVersion = Environment.Version.ToString() });
            lock (Gate)
            {
                string path = Path.Combine(EnsureDirectory(dataDirectory), "events-" + now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ".jsonl");
                if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
                File.AppendAllText(path, line + Environment.NewLine, new System.Text.UTF8Encoding(false));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException) { }
    }
}
