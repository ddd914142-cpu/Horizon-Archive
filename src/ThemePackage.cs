using System.IO;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace HorizonArchive;

/// <summary>Data-only .hatheme v1 codec. Never extracts archive paths to disk.</summary>
internal static class ThemePackage
{
    internal sealed record Manifest(string Format, int Version, string Name, string BasePreset);
    internal sealed record Appearance(string Fit = "cover", double BackgroundOpacity = 1, double SurfaceOpacity = 1, bool Muted = true, bool Loop = true, double Volume = 0,
        double PositionX = 50, double PositionY = 50, double Dim = 0, double Blur = 0, double Brightness = 100, double Saturation = 100, double VideoSpeed = 1, bool PauseUnfocused = false,
        string? CarPreviewMode = null, string? CarPreviewColor = null, string? PartPreviewMode = null, string? PartPreviewColor = null, string? SolidColor = null,
        double? PanelOpacity = null, double? CardOpacity = null, double? TableOpacity = null, double? NavigationOpacity = null, double? DialogOpacity = null, double SurfaceBlur = 0, double BackgroundScale = 1, string DimColor = "#000000");
    internal sealed record Package(Manifest Metadata, Dictionary<string, string> Palette, Appearance Appearance, byte[] PreviewPng, string? BackgroundName = null, byte[]? Background = null);
    private const int JsonLimit = 128 * 1024, PreviewLimit = 2 * 1024 * 1024, MediaLimit = 128 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 16 };
    private static readonly Regex Token = new(@"\A[A-Za-z][A-Za-z0-9]{0,31}\.[A-Za-z][A-Za-z0-9]{0,47}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Color = new(@"\A#(?:[0-9a-f]{3}|[0-9a-f]{4}|[0-9a-f]{6}|[0-9a-f]{8})\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> Presets = new(StringComparer.Ordinal) { "horizon", "midnight", "carbon", "daylight", "neon", "monochrome" };
    private static readonly HashSet<string> MediaNames = new(StringComparer.Ordinal) { "media/background.png", "media/background.jpg", "media/background.jpeg", "media/background.webp", "media/background.bmp", "media/background.gif", "media/background.mp4", "media/background.webm" };

    internal static byte[] Export(Package package)
    {
        Validate(package);
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "manifest.json", Encode(package.Metadata));
            Write(archive, "palette.json", Encode(package.Palette));
            Write(archive, "appearance.json", Encode(package.Appearance));
            Write(archive, "preview.png", package.PreviewPng);
            if (package.Background is not null) Write(archive, package.BackgroundName!, package.Background);
        }
        return buffer.ToArray();
    }

    internal static Package Import(byte[] data)
    {
        if (data is null || data.Length > MediaLimit + PreviewLimit + 3 * JsonLimit) throw new InvalidDataException("Invalid theme package size.");
        using var buffer = new MemoryStream(data, writable: false);
        using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);
        if (archive.Entries.Count is < 4 or > 5) throw new InvalidDataException("Invalid theme package entries.");
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            string name = entry.FullName;
            if (name is not ("manifest.json" or "palette.json" or "appearance.json" or "preview.png") && !MediaNames.Contains(name)) throw new InvalidDataException("Unexpected theme package entry.");
            if (!entries.TryAdd(name, entry)) throw new InvalidDataException("Duplicate theme package entry.");
        }
        T ReadJson<T>(string name) => JsonSerializer.Deserialize<T>(Read(entries, name, JsonLimit), Json) ?? throw new InvalidDataException("Empty theme package data.");
        var manifest = ReadJson<Manifest>("manifest.json");
        var palette = ReadJson<Dictionary<string, string>>("palette.json");
        var appearance = ReadJson<Appearance>("appearance.json");
        var preview = Read(entries, "preview.png", PreviewLimit);
        var media = entries.Keys.Where(MediaNames.Contains).ToArray();
        if (media.Length > 1) throw new InvalidDataException("Multiple theme backgrounds.");
        var result = new Package(manifest, palette, appearance, preview, media.FirstOrDefault(), media.Length == 0 ? null : Read(entries, media[0], MediaLimit));
        Validate(result); return result;
    }

    internal static void Validate(Package p)
    {
        if (p.Metadata is null || p.Metadata.Format != "HorizonArchiveTheme" || p.Metadata.Version != 1 || string.IsNullOrWhiteSpace(p.Metadata.Name) || p.Metadata.Name.Length > 120 || !Presets.Contains(p.Metadata.BasePreset ?? "")) throw new InvalidDataException("Invalid theme metadata.");
        ValidatePalette(p.Palette);
        ValidateAppearance(p.Appearance);
        if (p.PreviewPng is null || p.PreviewPng.Length > PreviewLimit || !PngHeaderValid(p.PreviewPng)) throw new InvalidDataException("Invalid theme preview.");
        if ((p.Background is null) != (p.BackgroundName is null) || (p.Background is not null && (p.Background.Length > MediaLimit || !MediaNames.Contains(p.BackgroundName!) || !MediaHeaderMatches(p.BackgroundName!, p.Background)))) throw new InvalidDataException("Invalid theme background.");
        if (p.Background is not null && p.Appearance.SolidColor is not null) throw new InvalidDataException("Theme background modes conflict.");
    }
    internal static void ValidateAppearance(Appearance? value)
    {
        static bool InRange(double n, double minimum, double maximum) => double.IsFinite(n) && n >= minimum && n <= maximum;
        if (value is null || value.Fit is not ("cover" or "contain" or "stretch" or "original" or "repeat") ||
            !InRange(value.BackgroundOpacity, 0, 1) || !InRange(value.SurfaceOpacity, 0, 1) || !InRange(value.Volume, 0, 1) ||
            !InRange(value.PositionX, 0, 100) || !InRange(value.PositionY, 0, 100) || !InRange(value.Dim, 0, 1) ||
            !InRange(value.Blur, 0, 30) || !InRange(value.Brightness, 0, 200) || !InRange(value.Saturation, 0, 200) ||
            !InRange(value.VideoSpeed, .25, 2)) throw new InvalidDataException("Invalid theme appearance.");
        static bool ValidPreview(string? mode, string? color) => mode is null && color is null ||
            mode is not null && color is not null && AppSettings.IsPreviewBackgroundValid(new AppSettings.PreviewBackground { Mode = mode, Color = color });
        if (!ValidPreview(value.CarPreviewMode, value.CarPreviewColor) || !ValidPreview(value.PartPreviewMode, value.PartPreviewColor)) throw new InvalidDataException("Invalid theme preview background.");
        if (!AppSettings.IsSolidBackgroundValid(value.SolidColor)) throw new InvalidDataException("Invalid solid background color.");
        if (!InRange(value.SurfaceBlur, 0, 16) || !InRange(value.BackgroundScale, .25, 3) || value.DimColor is null || !AppSettings.IsSolidBackgroundValid(value.DimColor) || new[] { value.PanelOpacity, value.CardOpacity, value.TableOpacity, value.NavigationOpacity, value.DialogOpacity }.Any(n => n.HasValue && !InRange(n.Value, 0, 1))) throw new InvalidDataException("Invalid surface appearance.");
    }
    internal static void ValidatePalette(Dictionary<string, string>? palette)
    {
        if (palette is null || palette.Count > 1024) throw new InvalidDataException("Invalid theme palette.");
        foreach (var (key, value) in palette)
            if (!Token.IsMatch(key) || value is null || (!Color.IsMatch(value) && !(value.StartsWith('@') && Token.IsMatch(value[1..])))) throw new InvalidDataException("Invalid theme color token.");
        var visiting = new HashSet<string>(StringComparer.Ordinal); var visited = new HashSet<string>(StringComparer.Ordinal);
        void Visit(string key)
        {
            if (visited.Contains(key)) return;
            if (!visiting.Add(key)) throw new InvalidDataException("Cyclic theme color inheritance.");
            if (palette.TryGetValue(key, out var value) && value.StartsWith('@') && palette.ContainsKey(value[1..])) Visit(value[1..]);
            visiting.Remove(key); visited.Add(key);
        }
        foreach (string key in palette.Keys) Visit(key);
    }
    // Header checks reject mismatched or obviously malformed files; they are not full media decoding.
    private static bool PngHeaderValid(ReadOnlySpan<byte> data)
    {
        if (data.Length < 33 || !data.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
            BinaryPrimitives.ReadUInt32BigEndian(data.Slice(8, 4)) != 13 || !data.Slice(12, 4).SequenceEqual("IHDR"u8)) return false;
        uint width = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(16, 4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(20, 4));
        return width is > 0 and <= 8192 && height is > 0 and <= 8192;
    }
    internal static bool MediaHeaderMatches(string name, ReadOnlySpan<byte> data) => Path.GetExtension(name) switch
    {
        ".png" => PngHeaderValid(data),
        ".jpg" or ".jpeg" => data.StartsWith(new byte[] { 0xff, 0xd8, 0xff }),
        ".gif" => data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8),
        ".bmp" => data.StartsWith("BM"u8),
        ".webp" => data.Length >= 12 && data.StartsWith("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8),
        ".mp4" => data.Length >= 12 && data.Slice(4, 4).SequenceEqual("ftyp"u8),
        ".webm" => data.StartsWith(new byte[] { 0x1a, 0x45, 0xdf, 0xa3 }),
        _ => false
    };
    private static byte[] Read(Dictionary<string, ZipArchiveEntry> entries, string name, int maximum)
    {
        if (!entries.TryGetValue(name, out var entry) || entry.Length < 0 || entry.Length > maximum) throw new InvalidDataException("Invalid theme package entry size.");
        using var stream = entry.Open(); using var output = new MemoryStream(); var bytes = new byte[81920]; int count;
        while ((count = stream.Read(bytes, 0, bytes.Length)) > 0) { if (output.Length + count > maximum) throw new InvalidDataException("Theme package entry too large."); output.Write(bytes, 0, count); }
        return output.ToArray();
    }
    private static byte[] Encode<T>(T value)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        if (bytes.Length > JsonLimit) throw new InvalidDataException("Theme package data too large.");
        return bytes;
    }
    private static void Write(ZipArchive archive, string name, byte[] data) { using var stream = archive.CreateEntry(name, CompressionLevel.Optimal).Open(); stream.Write(data); }
}
