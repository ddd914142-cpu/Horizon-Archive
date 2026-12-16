namespace HorizonArchive;

internal sealed class SavedWindowPlacement
{
    public int Left { get; set; }
    public int Top { get; set; }
    public int Right { get; set; }
    public int Bottom { get; set; }
    public bool Maximized { get; set; }

    internal bool IsValid => (long)Right - Left is >= 100 and <= 32768 && (long)Bottom - Top is >= 100 and <= 32768;
}

