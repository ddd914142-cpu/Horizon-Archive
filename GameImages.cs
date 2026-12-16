using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BCnEncoder.Decoder;
using BCnEncoder.Shared;
using SkiaSharp;

namespace HorizonArchive;

// Manifest layout based on Forza Mod Tool GarageThumbnailCache; upstream license is unverified.
internal static class GameImages
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();
    private static string? gameRoot;

    internal static void Reset() { lock (Gate) { gameRoot = null; Cache.Clear(); } }

    internal static ImageSource? Car(GarageReader.GarageEntry car)
    {
        lock (Gate)
        {
            string key = $"car:{car.CarId}:{car.Thumbnail}";
            if (Cache.TryGetValue(key, out var cached)) return cached;
            ImageSource? image = null;
            try { image = FromCache(car.Thumbnail); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { }
            if (image is null) try { image = FromStock(car.CarId); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or FileNotFoundException) { }
            if (image is not null) Cache[key] = image;
            return image;
        }
    }

    internal static ImageSource? StockCar(long carId)
    {
        lock (Gate)
        {
            string key = $"stock:{carId}";
            if (Cache.TryGetValue(key, out var cached)) return cached;
            try
            {
                var image = FromStock(carId);
                if (image is not null) Cache[key] = image;
                return image;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { return null; }
        }
    }

    internal static ImageSource? Upgrade(string iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath)) return null;
        const string marker = "\\Upgrade_Parts\\";
        int start = iconPath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0) return null;
        string name = iconPath[(start + marker.Length)..].Replace('\\', '/');
        if (name.Contains("..", StringComparison.Ordinal)) return null;
        lock (Gate)
        {
            string key = "upgrade:" + name;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            try
            {
                gameRoot ??= GarageDiscovery.FindGameRoot();
                string path = Path.Combine(gameRoot, "media", "UI", "Textures", "Data_Bound", "Upgrade_Parts.zip");
                using var zip = ZipFile.OpenRead(path);
                var entry = zip.Entries.FirstOrDefault(e => e.FullName.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (entry is null || entry.Length > 32 * 1024 * 1024) return null;
                using var source = entry.Open(); using var buffer = new MemoryStream(); source.CopyTo(buffer);
                var image = FromSwatch(buffer.ToArray());
                if (image is not null) Cache[key] = image;
                return image;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { return null; }
        }
    }

    private static ImageSource? FromCache(string? reference)
    {
        if (reference is null || !Regex.IsMatch(reference, @"\ACTN:[0-9]+_[A-Za-z0-9_]{1,1000}\z", RegexOptions.IgnoreCase)) return null;
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ForzaHorizon6", "LocalStorage_Cache", "CacheThumbnails");
        string path = Path.Combine(root, ".manifest");
        if (!File.Exists(path) || new FileInfo(path).Length > 16 * 1024 * 1024) return null;
        using var reader = new BinaryReader(File.OpenRead(path), new UTF8Encoding(false, true));
        if (reader.ReadUInt32() != 2) return null;
        uint count = reader.ReadUInt32(); if (count > 20000) return null;
        string target = reference[4..] + "_bigThumb.webp";
        string? found = null;
        for (int i = 0; i < count; i++)
        {
            int len = reader.ReadInt32();
            if (len < 1 || len > 2048) return null;
            byte[] name = reader.ReadBytes(len), guid = reader.ReadBytes(16);
            if (name.Length != len || guid.Length != 16) return null;
            if (string.Equals(Encoding.UTF8.GetString(name), target, StringComparison.OrdinalIgnoreCase))
            { if (found is not null) return null; found = Path.Combine(root, new Guid(guid).ToString() + ".webp"); }
        }
        if (found is null || !File.Exists(found) || new FileInfo(found).Length > 8 * 1024 * 1024) return null;
        using var bitmap = SKBitmap.Decode(found);
        if (bitmap is null) return null;
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return DecodePng(data.ToArray());
    }

    private static ImageSource? FromStock(long carId)
    {
        gameRoot ??= GarageDiscovery.FindGameRoot();
        string dir = Path.Combine(gameRoot, "media", "Stripped");
        string target = $"thumbnail_{carId}_big.swatchbin";
        foreach (var path in Directory.EnumerateFiles(dir, "RC*.zip").Where(p => !p.Contains("hires", StringComparison.OrdinalIgnoreCase)))
        {
            using var zip = ZipFile.OpenRead(path);
            var entry = zip.Entries.FirstOrDefault(e => Path.GetFileName(e.FullName).Equals(target, StringComparison.OrdinalIgnoreCase));
            if (entry is null || entry.Length > 32 * 1024 * 1024) continue;
            using var stream = entry.Open(); using var ms = new MemoryStream(); stream.CopyTo(ms);
            return FromSwatch(ms.ToArray());
        }
        return null;
    }

    private static ImageSource? FromSwatch(byte[] bytes)
    {
        if (bytes.Length < 12 || !bytes.AsSpan(0, 4).SequenceEqual("burG"u8)) return null;
        int tag = bytes.AsSpan().IndexOf("HCXT"u8); if (tag < 0 || tag + 76 > bytes.Length) return null;
        int width = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(tag + 32));
        int height = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(tag + 36));
        int format = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(tag + 72));
        int offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8));
        if (format != 9 || width < 1 || width > 4096 || height < 1 || height > 4096 || offset < 0) return null;
        int length = ((width + 3) / 4) * ((height + 3) / 4) * 16;
        if (offset > bytes.Length - length) return null;
        var pixels = new BcDecoder().DecodeRaw(bytes.AsSpan(offset, length).ToArray(), width, height, CompressionFormat.Bc7);
        byte[] rgba = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i++) { rgba[i * 4] = pixels[i].b; rgba[i * 4 + 1] = pixels[i].g; rgba[i * 4 + 2] = pixels[i].r; rgba[i * 4 + 3] = pixels[i].a; }
        var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, rgba, width * 4);
        image.Freeze(); return image;
    }

    private static ImageSource DecodePng(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = stream; image.EndInit(); image.Freeze(); return image;
    }
}

