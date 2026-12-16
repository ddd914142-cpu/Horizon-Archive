using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace HorizonArchive;

internal static class CatalogStore
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private static readonly string Folder = Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive");
    private static readonly string PathName = Path.Combine(Folder, "catalog.json");
    private static readonly string[] Expected = { "Make", "Car Name", "Car Type", "Car Class", "Country", "Collection", "Add-Ons" };
    internal sealed record Snapshot(int Version, DateTimeOffset UpdatedAt, List<Car> Cars);

    internal static Snapshot? Load()
    {
        if (!File.Exists(PathName)) return null;
        return ParseStored(File.ReadAllText(PathName));
    }

    internal static Snapshot ParseStored(string text)
    {
        var snapshot = JsonSerializer.Deserialize<Snapshot>(text, Json) ?? throw new InvalidDataException(NativeLocalization.Text("error.catalogEmpty"));
        if (snapshot.Version != 1 || snapshot.Cars is null) throw new InvalidDataException(NativeLocalization.Text("error.catalogUnsupported"));
        Validate(snapshot.Cars);
        return snapshot;
    }

    internal static async Task<Snapshot> Download()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 8_000_000 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("HorizonArchive/0.1");
        return await DownloadFrom(client);
    }

    internal static async Task<Snapshot> DownloadFrom(HttpClient client)
    {
        using var response = await client.GetAsync("https://forza.net/fh6cars");
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > 8_000_000) throw new InvalidDataException(NativeLocalization.Text("error.catalogTooLarge"));
        string html = await response.Content.ReadAsStringAsync();
        return Parse(html);
    }

    internal static Snapshot Parse(string html)
    {
        var document = new HtmlDocument(); document.LoadHtml(html);
        var table = document.DocumentNode.SelectNodes("//table")?.FirstOrDefault(t =>
        {
            var head = t.SelectSingleNode(".//tr");
            return head is not null && Cells(head).SequenceEqual(Expected, StringComparer.OrdinalIgnoreCase);
        }) ?? throw new InvalidDataException(NativeLocalization.Text("error.catalogChanged"));
        var rows = table.SelectNodes(".//tr")?.Skip(1) ?? Enumerable.Empty<HtmlNode>();
        var cars = new List<Car>();
        foreach (var row in rows)
        {
            var cells = Cells(row); if (cells.Length != 7) throw new InvalidDataException(NativeLocalization.Text("error.catalogRow"));
            var classification = Regex.Match(cells[3], @"^(\d+)\s+([A-Z][0-9]?)$");
            var year = Regex.Match(cells[1], @"^(\d{4})\s+(.+)$");
            if (!classification.Success || !year.Success) throw new InvalidDataException(NativeLocalization.Text("error.catalogCar"));
            cars.Add(new Car { Make = cells[0], Name = cells[1], Year = int.Parse(year.Groups[1].Value), Model = year.Groups[2].Value,
                Type = cells[2], Pi = int.Parse(classification.Groups[1].Value), Class = classification.Groups[2].Value,
                Country = cells[4], Collection = cells[5], AddOns = cells[6] });
        }
        Validate(cars);
        return new Snapshot(1, DateTimeOffset.Now, cars);
    }

    private static string[] Cells(HtmlNode row) => (row.SelectNodes("./th|./td") ?? Enumerable.Empty<HtmlNode>())
        .Select(n => Regex.Replace(HtmlEntity.DeEntitize(n.InnerText).Replace('\u00a0', ' '), @"\s+", " ").Trim()).ToArray();
    private static void Validate(List<Car> cars)
    {
        if (cars.Count < 500 || cars.Any(c => string.IsNullOrWhiteSpace(c.Name)) || cars.Select(c => c.Name).Distinct(StringComparer.Ordinal).Count() != cars.Count)
            throw new InvalidDataException(NativeLocalization.Text("error.catalogIncomplete", ("count", cars.Count)));
    }
    internal static void Save(Snapshot snapshot)
    {
        Validate(snapshot.Cars); Directory.CreateDirectory(Folder);
        string temp = Path.Combine(Folder, $"catalog-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(snapshot, Json));
            if (File.Exists(PathName)) File.Replace(temp, PathName, null); else File.Move(temp, PathName);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
