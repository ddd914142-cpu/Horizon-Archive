using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace HorizonArchive;

// Windows adjusts an entirely off-screen placement when displays change.
internal static class WindowPlacementNative
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length, Flags, ShowCommand;
        public Point MinPosition, MaxPosition;
        public Rect NormalPosition;
    }
    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr handle, ref Placement placement);
    [DllImport("user32.dll")] private static extern bool SetWindowPlacement(IntPtr handle, ref Placement placement);

    internal static SavedWindowPlacement? Capture(Window window)
    {
        var native = new Placement { Length = Marshal.SizeOf<Placement>() };
        if (!GetWindowPlacement(new WindowInteropHelper(window).Handle, ref native)) return null;
        var rect = native.NormalPosition;
        var result = new SavedWindowPlacement { Left = rect.Left, Top = rect.Top, Right = rect.Right, Bottom = rect.Bottom,
            Maximized = native.ShowCommand == 3 || (native.ShowCommand == 2 && (native.Flags & 2) != 0) };
        return result.IsValid ? result : null;
    }

    internal static void Restore(Window window, SavedWindowPlacement value)
    {
        if (!value.IsValid) return;
        var native = new Placement { Length = Marshal.SizeOf<Placement>(), ShowCommand = value.Maximized ? 3 : 1,
            NormalPosition = new Rect { Left = value.Left, Top = value.Top, Right = value.Right, Bottom = value.Bottom } };
        SetWindowPlacement(new WindowInteropHelper(window).Handle, ref native);
    }
}
