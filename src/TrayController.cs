using Forms = System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace HorizonArchive;

// NotifyIcon is supplied by the Windows Desktop runtime and disposed with the window.
internal sealed class TrayController : IDisposable
{
    private readonly Forms.NotifyIcon icon;
    private readonly System.Drawing.Icon? applicationIcon;
    private System.Drawing.Icon? themedIcon;
    private readonly Forms.ContextMenuStrip menu;
    private readonly Forms.ToolStripMenuItem open, exit;

    internal TrayController(Action restore, Action close)
    {
        menu = new Forms.ContextMenuStrip();
        open = new Forms.ToolStripMenuItem(); exit = new Forms.ToolStripMenuItem();
        open.Click += (_, _) => restore(); exit.Click += (_, _) => close();
        menu.Items.Add(open); menu.Items.Add(exit);
        applicationIcon = Environment.ProcessPath is { } executable ? System.Drawing.Icon.ExtractAssociatedIcon(executable) : null;
        icon = new Forms.NotifyIcon { Icon = applicationIcon ?? System.Drawing.SystemIcons.Application, Text = "Horizon Archive", ContextMenuStrip = menu };
        icon.DoubleClick += (_, _) => restore();
        RefreshText(); icon.Visible = true;
    }

    internal void RefreshText()
    {
        open.Text = NativeLocalization.Text("tray.open");
        exit.Text = NativeLocalization.Text("tray.exit");
    }

    internal void SetThemeIcon(BitmapSource source)
    {
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(source));
        using var stream = new System.IO.MemoryStream(); encoder.Save(stream); stream.Position = 0;
        using var bitmap = new System.Drawing.Bitmap(stream);
        var handle = bitmap.GetHicon();
        try
        {
            var next = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone();
            try { icon.Icon = next; } catch { next.Dispose(); throw; }
            var previous = themedIcon; themedIcon = next; previous?.Dispose();
        }
        finally { DestroyIcon(handle); }
    }

    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);

    public void Dispose() { icon.Visible = false; icon.Dispose(); themedIcon?.Dispose(); applicationIcon?.Dispose(); menu.Dispose(); }
}
