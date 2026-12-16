using System.IO;

namespace HorizonArchive;

/// <summary>Read-only, bounded check to avoid importing a save being written.</summary>
internal static class SaveStability
{
    internal readonly record struct Stamp(long Length, DateTime ModifiedUtc);
    internal static Stamp Read(string path)
    {
        var file = new FileInfo(path); file.Refresh();
        if (!file.Exists) throw new FileNotFoundException(NativeLocalization.Text("native.autoSaveUnavailable"));
        return new Stamp(file.Length, file.LastWriteTimeUtc);
    }
    internal static async Task<Stamp> WaitAsync(string path, CancellationToken cancellationToken = default)
    {
        Exception? lastError = null;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                var before = Read(path);
                await Task.Delay(1000, cancellationToken);
                var after = Read(path);
                if (before == after && after.Length > 0 && DateTime.UtcNow - after.ModifiedUtc >= TimeSpan.FromSeconds(2)) return after;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { lastError = ex; await Task.Delay(1000, cancellationToken); }
        }
        throw new IOException(NativeLocalization.Text("native.autoSaveUnstable"), lastError);
    }
}
