using System.IO;
using Microsoft.Win32;

namespace HorizonArchive;

internal interface IStartupStore
{
    object? Read();
    void Write(string command);
    void Remove();
}

internal sealed class WindowsStartupStore : IStartupStore
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string EntryName = "HorizonArchive";
    public object? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, false);
        return key?.GetValue(EntryName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
    }
    public void Write(string command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath, true) ?? throw new IOException("Startup registry is unavailable.");
        key.SetValue(EntryName, command, RegistryValueKind.String);
    }
    public void Remove()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, true);
        key?.DeleteValue(EntryName, false);
    }
}

internal static class StartupRegistration
{
    internal sealed record Status(bool Available, bool Registered, bool Current, bool Conflict, string? Path);

    internal static string PreferredExecutable(string executable)
    {
        string full = System.IO.Path.GetFullPath(executable);
        var directory = Directory.GetParent(full);
        if (directory is not null && string.Equals(directory.Name, "app", StringComparison.OrdinalIgnoreCase) && directory.Parent is not null)
        {
            string launcher = System.IO.Path.Combine(directory.Parent.FullName, "HorizonArchive.exe");
            if (File.Exists(launcher)) return launcher;
        }
        return full;
    }

    private static string Command(string executable)
    {
        if (string.IsNullOrWhiteSpace(executable) || !System.IO.Path.IsPathFullyQualified(executable) || executable.Contains('"') ||
            !string.Equals(System.IO.Path.GetFileName(executable), "HorizonArchive.exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid application executable for startup.");
        string command = '"' + System.IO.Path.GetFullPath(executable) + '"';
        if (command.Length > 260) throw new InvalidDataException("Startup path is too long for Windows.");
        return command;
    }

    internal static Status Inspect(IStartupStore store, string executable)
    {
        string legacy = Command(executable);
        string expected = Command(PreferredExecutable(executable));
        object? value = store.Read();
        if (value is null) return new(true, false, false, false, null);
        if (value is not string command || command.Length < 3 || command[0] != '"' || command[^1] != '"') return new(true, false, false, true, null);
        string candidate = command[1..^1];
        try
        {
            string normalized = Command(candidate);
            return new(true, true, string.Equals(normalized, expected, StringComparison.OrdinalIgnoreCase) || string.Equals(normalized, legacy, StringComparison.OrdinalIgnoreCase), false, System.IO.Path.GetFullPath(candidate));
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or NotSupportedException or PathTooLongException) { return new(true, false, false, true, null); }
    }

    internal static Status Set(IStartupStore store, string executable, bool enabled)
    {
        var current = Inspect(store, executable);
        if (current.Conflict) throw new InvalidDataException("The startup entry is not a Horizon Archive executable.");
        if (enabled) store.Write(Command(PreferredExecutable(executable))); else if (current.Registered) store.Remove();
        return Inspect(store, executable);
    }

    internal static Status Current()
    {
        try { return Inspect(new WindowsStartupStore(), Environment.ProcessPath ?? ""); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidDataException or ArgumentException)
        { return new(false, false, false, false, null); }
    }
}
