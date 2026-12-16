using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HorizonArchive;

/// <summary>Copies background images into an application-owned directory without altering source files.</summary>
internal static class BackgroundLibrary
{
    internal sealed class Item
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Extension { get; set; } = "";
        [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
    }
    internal sealed class Library
    {
        public int Version { get; set; } = 1;
        public List<Item> Items { get; set; } = new();
        [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
    }
    internal sealed record ItemView(string Id, string Name, string Extension, bool? IsAnimated);
    internal static List<ItemView> Describe(Library library) => library.Items.Select(item => new ItemView(item.Id, item.Name, item.Extension,
        item.Extension is ".gif" or ".webp" ? BackgroundStillFrame.IsAnimated(AssetPath(item)) : null)).ToList();
    private static readonly HashSet<string> Extensions = new(StringComparer.Ordinal) { ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif", ".mp4", ".webm" };
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, MaxDepth = 32 };
    private static string Root => Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive");
    internal static string AssetsDirectory => Path.Combine(Root, "background-assets");
    private static string IndexPath => Path.Combine(Root, "backgrounds.json");
    internal static string AssetPath(Item item)
    {
        if (!Guid.TryParse(item.Id, out var id) || id == Guid.Empty || !Extensions.Contains(item.Extension)) throw new InvalidDataException("Invalid background identifier.");
        return Path.Combine(AssetsDirectory, id.ToString("N") + item.Extension);
    }
    internal static Library Read()
    {
        if (!File.Exists(IndexPath)) return new Library();
        var library = JsonSerializer.Deserialize<Library>(File.ReadAllText(IndexPath), Json) ?? throw new InvalidDataException("Empty background library.");
        Validate(library); return library;
    }
    internal static Item? Find(string? reference)
    {
        if (!Guid.TryParse(reference, out var id) || id == Guid.Empty) return null;
        return Read().Items.FirstOrDefault(item => Guid.TryParse(item.Id, out var candidate) && candidate == id);
    }
    internal static (long Bytes, int Count, int Missing) Measure()
    {
        var library = Read(); long bytes = 0; int missing = 0;
        foreach (var item in library.Items)
        {
            var file = new FileInfo(AssetPath(item));
            if (!file.Exists) { missing++; continue; }
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Background asset is a link.");
            bytes = checked(bytes + file.Length);
        }
        return (bytes, library.Items.Count, missing);
    }
    internal static void Remove(string reference, string? activeReference, Action<string>? deleteStaged = null)
    {
        if (!Guid.TryParse(reference, out var id) || id == Guid.Empty) throw new InvalidDataException("Invalid background identifier.");
        if (Guid.TryParse(activeReference, out var active) && active == id) throw new InvalidDataException("The active background cannot be removed.");
        var library = Read();
        var item = library.Items.FirstOrDefault(x => Guid.Parse(x.Id) == id) ?? throw new InvalidDataException("Background not found.");
        string path = AssetPath(item), staged = path + ".delete-" + Guid.NewGuid().ToString("N");
        bool moved = false;
        int originalIndex = library.Items.IndexOf(item);
        try
        {
            if (File.Exists(path)) { File.Move(path, staged); moved = true; }
            library.Items.Remove(item); Save(library);
        }
        catch
        {
            if (moved) File.Move(staged, path);
            throw;
        }
        if (moved)
        {
            try { (deleteStaged ?? File.Delete)(staged); }
            catch
            {
                File.Move(staged, path);
                library.Items.Insert(originalIndex, item);
                Save(library);
                throw;
            }
        }
    }
    internal static Item Import(string source)
    {
        string extension = Path.GetExtension(source).ToLowerInvariant();
        if (!Extensions.Contains(extension)) throw new InvalidDataException("Unsupported background format.");
        using var stream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        return ImportStream(Path.GetFileName(source), stream);
    }
    internal static Item ImportBytes(string name, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        using var stream = new MemoryStream(content, writable: false);
        return ImportStream(name, stream);
    }
    internal static Item ImportStream(string name, Stream content)
    {
        var library = Read();
        if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(name) != name || name.Contains('/') || name.Contains('\\')) throw new InvalidDataException("Invalid background name.");
        string extension = Path.GetExtension(name).ToLowerInvariant();
        if (!Extensions.Contains(extension)) throw new InvalidDataException("Unsupported background or file size.");
        byte[] header = new byte[64]; int used = 0, count;
        while (used < header.Length && (count = content.Read(header, used, header.Length - used)) > 0) used += count;
        if (!ThemePackage.MediaHeaderMatches("background" + extension, header.AsSpan(0, used))) throw new InvalidDataException("Background file does not match its format.");
        var item = new Item { Id = Guid.NewGuid().ToString(), Name = name, Extension = extension };
        if (item.Name.Length > 240) item.Name = item.Name[..240];
        Directory.CreateDirectory(AssetsDirectory);
        string destination = AssetPath(item);
        bool created = false;
        try
        {
            using (var stream = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true; long total = used; stream.Write(header, 0, used); byte[] buffer = new byte[81920];
                while ((count = content.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += count;
                    stream.Write(buffer, 0, count);
                }
                if (total == 0) throw new InvalidDataException("Empty background file.");
            }
            library.Items.Add(item); Save(library); return item;
        }
        catch { if (created && File.Exists(destination)) File.Delete(destination); throw; }
    }
    private static void Save(Library library)
    {
        Validate(library);
        if (File.Exists(IndexPath)) _ = Read();
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(library, Json);
        Directory.CreateDirectory(Root); string temporary = Path.Combine(Root, "backgrounds-" + Guid.NewGuid().ToString("N") + ".tmp");
        try { File.WriteAllBytes(temporary, data); if (File.Exists(IndexPath)) File.Replace(temporary, IndexPath, null); else File.Move(temporary, IndexPath); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    internal static void Validate(Library library)
    {
        if (library is null || library.Version != 1 || library.Items is null) throw new InvalidDataException("Unsupported background library.");
        var ids = new HashSet<Guid>();
        foreach (var item in library.Items)
            if (item is null || !Guid.TryParse(item.Id, out var id) || id == Guid.Empty || !ids.Add(id) || string.IsNullOrWhiteSpace(item.Name) || item.Name.Length > 240 || !Extensions.Contains(item.Extension)) throw new InvalidDataException("Invalid background library entry.");
    }
}
