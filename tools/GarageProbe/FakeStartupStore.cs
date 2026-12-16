using HorizonArchive;

internal sealed class FakeStartupStore : IStartupStore
{
    internal object? Value;
    internal bool FailWrites;
    public object? Read() => Value;
    public void Write(string command) { if (FailWrites) throw new IOException("Simulated write failure"); Value = command; }
    public void Remove() { if (FailWrites) throw new IOException("Simulated write failure"); Value = null; }
}
