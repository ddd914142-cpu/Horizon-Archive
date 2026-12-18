namespace HorizonArchive;

// Keep unknown and conflicting manual overrides rather than guessing which model they refer to.
internal static class CatalogReconciliation
{
    internal static (List<GarageReader.GarageEntry> Garage, Dictionary<string, bool> Overrides) Apply(
        IReadOnlyList<GarageReader.GarageEntry> garage, IReadOnlyDictionary<string, bool> overrides,
        IReadOnlyDictionary<long, string> namesById, IReadOnlySet<string> newNames,
        IReadOnlyDictionary<long, string>? previousNamesById = null)
    {
        var updated = garage.Select(entry => namesById.TryGetValue(entry.CarId, out var name) && newNames.Contains(name)
            ? entry with { CatalogName = name } : entry).ToList();
        var result = new Dictionary<string, bool>(overrides, StringComparer.Ordinal);
        // An automatic transfer needs a one-to-one relationship for both catalogues.
        // Multiple garage instances of the same CarId do not make a relationship ambiguous.
        var previous = previousNamesById ?? garage.Where(entry => entry.CatalogName is not null)
            .GroupBy(entry => entry.CarId).Where(group => group.Select(entry => entry.CatalogName).Distinct(StringComparer.Ordinal).Count() == 1)
            .ToDictionary(group => group.Key, group => group.First().CatalogName!);
        var oldUnique = previous.GroupBy(pair => pair.Value, StringComparer.Ordinal)
            .Where(group => group.Count() == 1).Select(group => group.First()).ToDictionary(pair => pair.Key, pair => pair.Value);
        var newUniqueIds = namesById.GroupBy(pair => pair.Value, StringComparer.Ordinal)
            .Where(group => group.Count() == 1).Select(group => group.First().Key).ToHashSet();
        var proposals = oldUnique.Where(pair => !newNames.Contains(pair.Value) && namesById.TryGetValue(pair.Key, out var name) &&
                newUniqueIds.Contains(pair.Key) && newNames.Contains(name))
            .Select(pair => (Old: pair.Value, New: namesById[pair.Key]))
            .GroupBy(pair => pair.New, StringComparer.Ordinal);
        foreach (var group in proposals)
        {
            var pairs = group.ToArray();
            if (pairs.Length == 1 && overrides.TryGetValue(pairs[0].Old, out bool value) && !result.ContainsKey(group.Key))
                result[group.Key] = value;
        }
        return (updated, result);
    }
}
