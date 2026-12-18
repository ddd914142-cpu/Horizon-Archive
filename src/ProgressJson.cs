using System.Text.Json;
using System.IO;

namespace HorizonArchive;

internal static class ProgressJson
{
    internal static HashSet<string> ReadNames(string json)
    {
        using var document = JsonDocument.Parse(json);
        JsonElement element = document.RootElement;
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (string key in new[] { "owned", "ownedNames", "cars", "progress" })
                if (element.TryGetProperty(key, out var value)) { element = value; break; }
        }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String) Add(item.GetString());
                else if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String &&
                    (!item.TryGetProperty("owned", out var owned) || IsTrue(owned))) Add(name.GetString());
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject()) if (IsTrue(property.Value)) Add(property.Name);
        }
        else throw new InvalidDataException(NativeLocalization.Text("error.progressFormat"));
        return names;
        void Add(string? value) { if (!string.IsNullOrWhiteSpace(value)) names.Add(value.Trim()); }
    }

    private static bool IsTrue(JsonElement value) => value.ValueKind == JsonValueKind.True ||
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int n) && n == 1 ||
        value.ValueKind == JsonValueKind.String && value.GetString() == "true";
}
