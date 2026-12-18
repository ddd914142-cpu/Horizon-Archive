using System.Text.RegularExpressions;

namespace HorizonArchive;

/// <summary>Persistence validation for local physical-key shortcuts.</summary>
internal static class ShortcutBindings
{
    internal sealed class Binding
    {
        public string Code { get; set; } = "";
        public bool Ctrl { get; set; }
        public bool Alt { get; set; }
        public bool Shift { get; set; }
        public bool Meta { get; set; }
    }

    private static readonly HashSet<string> ReservedCtrl = new(StringComparer.Ordinal)
    {
        "Digit0", "Numpad0", "Equal", "Minus", "NumpadAdd", "NumpadSubtract", "KeyW", "KeyT", "KeyN", "KeyL", "KeyR", "KeyP", "KeyS", "KeyC", "KeyV", "KeyX", "KeyA", "KeyZ", "KeyY", "KeyF"
    };

    internal static bool IsValid(Dictionary<string, Binding?>? bindings)
    {
        if (bindings is null || bindings.Count > 128) return false;
        var seen = new HashSet<(string, bool, bool, bool, bool)>();
        foreach (var (action, b) in bindings)
        {
            if (!Regex.IsMatch(action, @"^[A-Za-z][A-Za-z0-9._-]{0,63}$")) return false;
            if (b is null) continue;
            if (b.Code is null || !Regex.IsMatch(b.Code, @"^(?:Key[A-Z]|Digit[0-9]|Numpad[0-9]|F(?:[1-9]|1[0-2])|Escape|Space|Arrow(?:Up|Down|Left|Right))$") || b.Meta || b.Ctrl && b.Alt) return false;
            if (!b.Ctrl && !b.Alt && b.Code != "Escape" && !Regex.IsMatch(b.Code, @"^F(?:[1-9]|1[0-2])$")) return false;
            if (b.Ctrl && ReservedCtrl.Contains(b.Code)) return false;
            if (!seen.Add((b.Code, b.Ctrl, b.Alt, b.Shift, b.Meta))) return false;
        }
        return true;
    }
}
