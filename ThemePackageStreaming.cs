using System.IO;
using System.IO.Compression;

namespace HorizonArchive;

/// <summary>Streams theme media while retaining the existing v1 metadata validation.</summary>
internal static class ThemePackageStreaming
{
    internal sealed record Contents(ThemePackage.Package Package, string? MediaName);
    private static readonly HashSet<string> Metadata = new(StringComparer.Ordinal) { "manifest.json", "palette.json", "appearance.json", "preview.png" };
    private static readonly HashSet<string> Media = new(StringComparer.Ordinal) { "media/background.png", "media/background.jpg", "media/background.jpeg", "media/background.webp", "media/background.bmp", "media/background.gif", "media/background.mp4", "media/background.webm" };

    internal static Contents Inspect(ZipArchive archive)
    {
        var names = new HashSet<string>(StringComparer.Ordinal); string? mediaName = null;
        using var buffer = new MemoryStream();
        using (var small = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in archive.Entries)
            {
                if (!names.Add(entry.FullName)) throw new InvalidDataException("Duplicate theme package entry.");
                if (Media.Contains(entry.FullName)) { if (mediaName is not null) throw new InvalidDataException("Multiple theme backgrounds."); mediaName = entry.FullName; continue; }
                if (!Metadata.Contains(entry.FullName)) throw new InvalidDataException("Unexpected theme package entry.");
                int limit = entry.FullName == "preview.png" ? 2 * 1024 * 1024 : 128 * 1024;
                if (entry.Length > limit || entry.Length < 0) throw new InvalidDataException("Invalid theme package entry size.");
                using var input = entry.Open(); using var output = small.CreateEntry(entry.FullName).Open();
                CopyBounded(input, output, limit);
            }
        }
        var package = ThemePackage.Import(buffer.ToArray());
        if (mediaName is not null)
        {
            if (package.Appearance.SolidColor is not null) throw new InvalidDataException("Theme background modes conflict.");
            using var input = archive.GetEntry(mediaName)!.Open(); byte[] header = new byte[64]; int used = 0, count;
            while (used < header.Length && (count = input.Read(header, used, header.Length - used)) > 0) used += count;
            if (!ThemePackage.MediaHeaderMatches(mediaName, header.AsSpan(0, used))) throw new InvalidDataException("Invalid theme background.");
        }
        return new(package, mediaName);
    }

    internal static void Export(Stream output, ThemePackage.Package metadata, string? mediaName, Stream? media)
    {
        if ((media is null) != (mediaName is null) || (mediaName is not null && !Media.Contains(mediaName))) throw new InvalidDataException("Invalid theme background.");
        if (media is not null && metadata.Appearance.SolidColor is not null) throw new InvalidDataException("Theme background modes conflict.");
        byte[] smallBytes = ThemePackage.Export(metadata);
        using var input = new MemoryStream(smallBytes, writable: false);
        using var small = new ZipArchive(input, ZipArchiveMode.Read);
        using var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        foreach (var entry in small.Entries) { using var from = entry.Open(); using var to = archive.CreateEntry(entry.FullName, CompressionLevel.Optimal).Open(); from.CopyTo(to); }
        if (media is not null)
        {
            byte[] header = new byte[64]; int used = 0, count;
            while (used < header.Length && (count = media.Read(header, used, header.Length - used)) > 0) used += count;
            if (!ThemePackage.MediaHeaderMatches(mediaName!, header.AsSpan(0, used))) throw new InvalidDataException("Invalid theme background.");
            using var to = archive.CreateEntry(mediaName!, CompressionLevel.NoCompression).Open(); to.Write(header, 0, used); media.CopyTo(to);
        }
    }
    private static void CopyBounded(Stream source, Stream destination, int limit)
    {
        var bytes = new byte[81920]; int count, total = 0;
        while ((count = source.Read(bytes, 0, bytes.Length)) > 0) { total = checked(total + count); if (total > limit) throw new InvalidDataException("Theme metadata too large."); destination.Write(bytes, 0, count); }
    }
}
