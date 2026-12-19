using System.ComponentModel;
using System.Text.Json.Serialization;

namespace HorizonArchive;

public sealed class Car : INotifyPropertyChanged
{
    public string Make { get; set; } = "";
    public string Name { get; set; } = "";
    public int Year { get; set; }
    public string Model { get; set; } = "";
    public string Type { get; set; } = "";
    public int Pi { get; set; }
    [JsonPropertyName("class")] public string Class { get; set; } = "";
    public string Country { get; set; } = "";
    public string Collection { get; set; } = "";
    public string AddOns { get; set; } = "";
    public long? BaseCost { get; set; }
    private bool owned;
    [JsonIgnore] public bool Owned { get => owned; set { if (owned == value) return; owned = value; PropertyChanged?.Invoke(this, new(nameof(Owned))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
}
