using System.IO;
using System.Text;

namespace HorizonArchive;

/// <summary>Validates and installs user translation data without modifying the source.</summary>
internal static class LocalizationImport
{
    internal sealed record Candidate(string Language, string Content);
    internal sealed record Result(string Destination, string? PreviousCopy);
    internal static Candidate Read(string source)
    {
        if (!Path.GetExtension(source).Equals(".json", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(NativeLocalization.Text("languageImport.invalid"));
        var file = new FileInfo(source);
        if (!file.Exists || file.Length is <= 0 or > 2 * 1024 * 1024) throw new InvalidDataException(NativeLocalization.Text("languageImport.invalid"));
        string language = Path.GetFileNameWithoutExtension(source);
        string text;
        try { text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(source)); }
        catch (DecoderFallbackException) { throw new InvalidDataException(NativeLocalization.Text("languageImport.invalid")); }
        if (text.StartsWith('\uFEFF')) text = text[1..];
        if (!LocalizationCatalog.IsUsableUserCatalog(language, text)) throw new InvalidDataException(NativeLocalization.Text("languageImport.invalid"));
        return new(language, text);
    }
    internal static string Destination(string dataDirectory, Candidate candidate) => Path.Combine(dataDirectory, "locales", candidate.Language + ".json");
    internal static Result Install(string dataDirectory, Candidate candidate, bool replace)
    {
        if (!LocalizationCatalog.IsUsableUserCatalog(candidate.Language, candidate.Content)) throw new InvalidDataException(NativeLocalization.Text("languageImport.invalid"));
        string directory = Path.Combine(dataDirectory, "locales"), destination = Destination(dataDirectory, candidate);
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, ".locale-" + Guid.NewGuid().ToString("N") + ".tmp"), backup = destination + "." + Guid.NewGuid().ToString("N") + ".bak";
        try
        {
            File.WriteAllText(temporary, candidate.Content, new UTF8Encoding(false));
            if (replace) { File.Replace(temporary, destination, backup); return new(destination, backup); }
            File.Move(temporary, destination); return new(destination, null);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
