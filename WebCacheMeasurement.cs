using System.IO;

namespace HorizonArchive;

/// <summary>Best-effort size of the known WebView disk-cache directory, excluding profile storage.</summary>
internal static class WebCacheMeasurement
{
    internal sealed record Result(long Bytes, bool Partial);
    private const int EntryLimit = 100000;

    internal static Result Measure(string userDataFolder)
    {
        string root = Path.GetFullPath(userDataFolder); string current = root;
        try
        {
            var rootAttributes = File.GetAttributes(root);
            if ((rootAttributes & FileAttributes.Directory) == 0 || (rootAttributes & FileAttributes.ReparsePoint) != 0) return new(0, true);
            foreach (string part in new[] { "EBWebView", "Default", "Cache" })
            {
                current = Path.Combine(current, part);
                var attributes = File.GetAttributes(current);
                if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0) return new(0, true);
            }
        }
        catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException) { return new(0, false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return new(0, true); }
        long bytes = 0; bool partial = false; int entries = 0; var pending = new Stack<string>(); pending.Push(current);
        while (pending.TryPop(out string? directory))
        {
            try
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
                {
                    if (++entries > EntryLimit) return new(bytes, true);
                    try
                    {
                        FileAttributes attr = File.GetAttributes(entry);
                        if ((attr & FileAttributes.ReparsePoint) != 0) { partial = true; continue; }
                        if ((attr & FileAttributes.Directory) != 0) pending.Push(entry);
                        else { long size = new FileInfo(entry).Length; bytes = checked(bytes + size); }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OverflowException) { partial = true; }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { partial = true; }
        }
        return new(bytes, partial);
    }
}
