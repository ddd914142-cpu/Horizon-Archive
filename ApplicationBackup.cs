using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace HorizonArchive;

/// <summary>Streaming, data-only application backup container; no paths are extracted.</summary>
internal static class ApplicationBackup
{
    internal sealed record Input(string Name, Func<Stream> Open);
    internal sealed record Entry(string Name, long Length, string Sha256);
    internal sealed record Manifest(string Format, int Version, DateTimeOffset CreatedAt, List<Entry> Entries);
    private const long MaxPart = 64L * 1024 * 1024;
    private const int MaxManifest = 64 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 16 };
    private static readonly Regex Media = new(@"^media/[0-9a-f]{32}\.(?:png|jpg|jpeg|webp|bmp|gif|mp4|webm)$", RegexOptions.CultureInvariant);
    private static readonly Regex Locale = new(@"^locales/[A-Za-z]{2,3}(?:-[A-Za-z0-9]{2,8})*\.json$", RegexOptions.CultureInvariant);
    private static readonly string[] Required = ["garage.json", "settings.json", "themes.json", "backgrounds.json"];

    private static bool Allowed(string name) => name is "garage.json" or "settings.json" or "themes.json" or "backgrounds.json" or "catalog.json" or "ui-preferences.json" || Media.IsMatch(name) || Locale.IsMatch(name);
    internal static bool IsAllowedName(string name) => !string.IsNullOrEmpty(name) && Allowed(name);
    private static void ValidateNames(IEnumerable<string> names)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in names)
            if (string.IsNullOrEmpty(name) || !Allowed(name) || !seen.Add(name)) throw new InvalidDataException("Invalid or duplicate backup entry.");
        if (Required.Any(name => !seen.Contains(name))) throw new InvalidDataException("Incomplete or oversized backup entry list.");
    }
    private static (long Length, string Hash) Transfer(Stream source, Stream destination, bool media)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[128 * 1024]; long length = 0;
        for (int count; (count = source.Read(buffer, 0, buffer.Length)) != 0;)
        {
            length += count;
            if (!media && length > MaxPart) throw new InvalidDataException("Backup data exceeds limits.");
            hash.AppendData(buffer, 0, count); destination.Write(buffer, 0, count);
        }
        return (length, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    internal static Manifest Write(Stream output, IReadOnlyList<Input> inputs)
    {
        ArgumentNullException.ThrowIfNull(output); ArgumentNullException.ThrowIfNull(inputs);
        ValidateNames(inputs.Select(x => x.Name));
        var entries = new List<Entry>(); long total = 0;
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var input in inputs)
            {
                using var source = input.Open() ?? throw new InvalidDataException("Missing backup stream.");
                using var target = zip.CreateEntry(input.Name, CompressionLevel.Fastest).Open();
                var (length, hash) = Transfer(source, target, Media.IsMatch(input.Name)); total += length;
                entries.Add(new(input.Name, length, hash));
            }
            var manifest = new Manifest("HorizonArchiveApplicationBackup", 1, DateTimeOffset.UtcNow, entries);
            byte[] metadata = JsonSerializer.SerializeToUtf8Bytes(manifest, Json);
            if (metadata.Length > MaxManifest) throw new InvalidDataException("Backup manifest is too large.");
            using var dest = zip.CreateEntry("manifest.json", CompressionLevel.Fastest).Open(); dest.Write(metadata);
            return manifest;
        }
    }

    internal static Manifest Verify(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        if (zip.Entries.Count < 5) throw new InvalidDataException("Invalid backup entry count.");
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in zip.Entries)
            if (!entries.TryAdd(entry.FullName, entry)) throw new InvalidDataException("Duplicate archive entry.");
        if (!entries.Remove("manifest.json", out var manifestEntry) || manifestEntry.Length > MaxManifest) throw new InvalidDataException("Missing or oversized backup manifest.");
        ValidateNames(entries.Keys);
        Manifest manifest;
        using (var data = manifestEntry.Open())
        using (var buffer = new MemoryStream())
        {
            byte[] chunk = new byte[8192];
            for (int count; (count = data.Read(chunk, 0, chunk.Length)) != 0;)
            { if (buffer.Length + count > MaxManifest) throw new InvalidDataException("Backup manifest is too large."); buffer.Write(chunk, 0, count); }
            manifest = JsonSerializer.Deserialize<Manifest>(buffer.ToArray(), Json) ?? throw new InvalidDataException("Empty backup manifest.");
        }
        if (manifest.Format != "HorizonArchiveApplicationBackup" || manifest.Version != 1 || manifest.Entries is null || manifest.Entries.Count != entries.Count || manifest.Entries.Any(x => x is null)) throw new InvalidDataException("Unsupported or inconsistent backup manifest.");
        ValidateNames(manifest.Entries.Select(x => x.Name)); long total = 0;
        foreach (var item in manifest.Entries)
        {
            if (item is null || !entries.TryGetValue(item.Name, out var entry) || item.Length < 0 || (!Media.IsMatch(item.Name) && item.Length > MaxPart) || entry.Length != item.Length || item.Sha256 is null || !Regex.IsMatch(item.Sha256, @"^[0-9a-f]{64}$")) throw new InvalidDataException("Invalid backup entry metadata.");
            using var source = entry.Open(); var (length, hash) = Transfer(source, Stream.Null, Media.IsMatch(item.Name)); total += length;
            if (length != item.Length || !string.Equals(hash, item.Sha256, StringComparison.Ordinal)) throw new InvalidDataException("Backup entry checksum mismatch.");
        }
        return manifest;
    }
}
