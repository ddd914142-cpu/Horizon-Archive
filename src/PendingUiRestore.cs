using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace HorizonArchive;

/// <summary>Durable handoff of restored preferences to the isolated WebView profile.</summary>
internal static class PendingUiRestore
{
    private const string Name = "ui-preferences.pending.json";
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    internal sealed record Pending(string Json, string Digest);

    internal static Pending? Read(string directory)
    {
        string path = Path.Combine(directory, Name);
        if (!File.Exists(path)) return null;
        var info = new FileInfo(path);
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length > 1024 * 1024) throw new InvalidDataException("Invalid pending UI preferences.");
        byte[] bytes = File.ReadAllBytes(path);
        string json;
        try { json = StrictUtf8.GetString(bytes); }
        catch (DecoderFallbackException ex) { throw new InvalidDataException("Invalid pending UI preferences encoding.", ex); }
        UiPreferenceBackup.Validate(json);
        return new(json, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    internal static bool Acknowledge(string directory, string digest)
    {
        var pending = Read(directory);
        if (pending is null || !string.Equals(pending.Digest, digest, StringComparison.Ordinal)) return false;
        File.Delete(Path.Combine(directory, Name));
        return true;
    }
}
