using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HorizonArchive;

internal static class BrowserTransfer
{
    private sealed record Transfer(string? Format, int Version, List<string>? Owned, Profile? Profile);
    private sealed record Profile(int Version, List<Instance>? Instances);
    private sealed record Instance(long InstanceId, long CarId, string? Name, string? CatalogName, string? Make, int Year,
        [property: JsonPropertyName("class")] string? Class, int? PerformanceIndex, double? RawPerformanceIndex, string? Thumbnail, bool IsFavorite,
        List<GarageMetadata.Upgrade>? Upgrades, List<GarageReader.PurchasedPart>? PurchasedParts, string? TuneFileName, string? LiveryFileName, List<GarageReader.UnresolvedUpgrade>? UnresolvedUpgrades);

    internal static StateStore.State Read(string content)
    {
        var transfer = JsonSerializer.Deserialize<Transfer>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (transfer is null || transfer.Format != "HorizonArchiveBrowserTransfer" || transfer.Version != 1 ||
            (transfer.Owned is null && transfer.Profile is null) || transfer.Owned?.Any(string.IsNullOrWhiteSpace) == true ||
            (transfer.Profile is not null && (transfer.Profile.Version != 1 || transfer.Profile.Instances is null)))
            throw new InvalidDataException(NativeLocalization.Text("error.siteTransferInvalid"));
        var instances = transfer.Profile?.Instances ?? new();
        if (instances.Any(i => i is null || i.InstanceId <= 0 || i.CarId <= 0 || string.IsNullOrWhiteSpace(i.Name) || string.IsNullOrWhiteSpace(i.Class) || i.Upgrades is null || i.PurchasedParts is null) ||
            instances.Select(i => i.InstanceId).Distinct().Count() != instances.Count)
            throw new InvalidDataException(NativeLocalization.Text("error.siteTransferDuplicates"));
        var garage = instances.Select(i => new GarageReader.GarageEntry(i.InstanceId, i.CarId, i.Class!, i.PerformanceIndex, i.RawPerformanceIndex,
            i.Thumbnail, i.Name!, i.CatalogName, i.Make ?? "", i.Year, i.IsFavorite, i.Upgrades!, i.PurchasedParts!, i.TuneFileName, i.LiveryFileName, i.UnresolvedUpgrades)).ToList();
        var garageNames = garage.Where(i => i.CatalogName is not null).Select(i => i.CatalogName!).ToHashSet(StringComparer.Ordinal);
        var owned = transfer.Owned?.ToHashSet(StringComparer.Ordinal) ?? garageNames.ToHashSet(StringComparer.Ordinal);
        var overrides = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var name in owned.Except(garageNames)) overrides[name] = true;
        foreach (var name in garageNames.Except(owned)) overrides[name] = false;
        return new StateStore.State(2, DateTimeOffset.Now, owned.ToList(), garage, overrides);
    }
}
