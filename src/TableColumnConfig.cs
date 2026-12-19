namespace HorizonArchive;

internal sealed class TableColumnConfig
{
    internal static readonly string[] ColumnIds = ["action", "year", "make", "model", "type", "class", "pi", "price", "acquisition"];
    private static readonly string[] LegacyColumnIds = ["action", "year", "make", "model", "type", "class", "pi", "acquisition"];
    public List<string> Order { get; set; } = [.. ColumnIds];
    public List<string> Hidden { get; set; } = [];

    internal void MigrateLegacy()
    {
        if (Order is not null && Order.Count == LegacyColumnIds.Length && Order.Distinct(StringComparer.Ordinal).Count() == LegacyColumnIds.Length && Order.All(LegacyColumnIds.Contains))
            Order.Insert(Order.IndexOf("acquisition"), "price");
    }

    internal bool IsValid() => Order is not null && Hidden is not null &&
        (Order.Count == ColumnIds.Length && Order.Distinct(StringComparer.Ordinal).Count() == ColumnIds.Length && Order.All(ColumnIds.Contains) ||
         Order.Count == LegacyColumnIds.Length && Order.Distinct(StringComparer.Ordinal).Count() == LegacyColumnIds.Length && Order.All(LegacyColumnIds.Contains)) &&
        Hidden.Distinct(StringComparer.Ordinal).Count() == Hidden.Count && Hidden.All(ColumnIds.Contains) &&
        !Hidden.Contains("action") && !Hidden.Contains("model");
}
