using System.IO;
using SkiaSharp;

namespace HorizonArchive;

/// <summary>Decodes a single bounded still frame for resource-saving mode.</summary>
internal static class BackgroundStillFrame
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (long Length, long Modified, bool? Animated)> AnimationCache = new(StringComparer.OrdinalIgnoreCase);
    internal static bool? IsAnimated(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length <= 0) return null;
            long length = file.Length, modified = file.LastWriteTimeUtc.Ticks;
            if (AnimationCache.TryGetValue(path, out var cached) && cached.Length == length && cached.Modified == modified) return cached.Animated;
            using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            using var codec = SKCodec.Create(source);
            // Skia reports zero for some single-frame formats, including still WebP.
            bool? animated = codec is null ? null : codec.FrameCount > 1;
            AnimationCache[path] = (length, modified, animated); return animated;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }
    internal static byte[] Decode(string path)
    {
        using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (source.Length <= 0) throw new InvalidDataException("Invalid background size.");
        using var codec = SKCodec.Create(source) ?? throw new InvalidDataException("Cannot decode background.");
        var info = codec.Info;
        if (info.Width is < 1 or > 4096 || info.Height is < 1 or > 4096 || (long)info.Width * info.Height > 16_777_216) throw new InvalidDataException("Background dimensions exceed the still-frame limit.");
        using var bitmap = SKBitmap.Decode(codec) ?? throw new InvalidDataException("Cannot decode background frame.");
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100) ?? throw new InvalidDataException("Cannot encode background frame.");
        return data.ToArray();
    }
}
