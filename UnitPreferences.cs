using System.Text.Json;
using System.Text.Json.Serialization;

namespace HorizonArchive;

/// <summary>Display-unit preferences; no game measurements are modified.</summary>
internal sealed class UnitPreferences
{
    public string Preset { get; set; } = "custom";
    public string Speed { get; set; } = "km/h";
    public string Power { get; set; } = "kW";
    public string Torque { get; set; } = "Nm";
    public string Mass { get; set; } = "kg";
    public string Pressure { get; set; } = "bar";
    public string Temperature { get; set; } = "C";
    public string Distance { get; set; } = "km";
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    internal static bool IsValid(UnitPreferences? x, string? length)
    {
        if (x is null || !AppSettings.IsLengthUnitValid(length) || x.Preset is not ("custom" or "metric" or "imperial") ||
            x.Speed is not ("km/h" or "mph") || x.Power is not ("kW" or "PS" or "hp") || x.Torque is not ("Nm" or "lb-ft") ||
            x.Mass is not ("kg" or "lb") || x.Pressure is not ("bar" or "psi" or "kPa") || x.Temperature is not ("C" or "F") || x.Distance is not ("km" or "mi")) return false;
        return x.Preset switch
        {
            "metric" => length == "mm" && x.Speed == "km/h" && x.Power == "kW" && x.Torque == "Nm" && x.Mass == "kg" && x.Pressure == "bar" && x.Temperature == "C" && x.Distance == "km",
            "imperial" => length == "in" && x.Speed == "mph" && x.Power == "hp" && x.Torque == "lb-ft" && x.Mass == "lb" && x.Pressure == "psi" && x.Temperature == "F" && x.Distance == "mi",
            _ => true
        };
    }
}
