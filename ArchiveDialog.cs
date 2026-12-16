using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HorizonArchive;

internal sealed class ArchiveDialog : Window
{
    private ArchiveDialog(Window owner, string message, bool confirm, bool error)
    {
        Owner = owner; Title = "Horizon Archive"; ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent; Width = 440; SizeToContent = SizeToContent.Height;
        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(new TextBlock { Text = error ? NativeLocalization.Text("native.errorHeading") : confirm ? NativeLocalization.Text("native.confirmHeading") : "HORIZON ARCHIVE", Foreground = Brush(error ? "#FF8F8F" : "#D2FF43"), FontWeight = FontWeights.Bold, FontSize = 12, Margin = new Thickness(0, 0, 0, 13) });
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = Brush("#EEF2ED"), FontSize = 14, LineHeight = 21 };
        panel.Children.Add(new ScrollViewer { Content = text, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        if (confirm)
        {
            var cancel = new Button { Content = NativeLocalization.Text("native.cancel"), MinWidth = 94, Padding = new Thickness(15, 9, 15, 9), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            buttons.Children.Add(cancel);
        }
        var accept = new Button { Content = confirm ? NativeLocalization.Text("native.continue") : NativeLocalization.Text("native.ok"), MinWidth = 105, Padding = new Thickness(15, 9, 15, 9), Background = Brush("#D2FF43"), Foreground = Brush("#172013"), FontWeight = FontWeights.Bold, IsDefault = true };
        accept.Click += (_, _) => DialogResult = true;
        buttons.Children.Add(accept); panel.Children.Add(buttons);
        Content = new Border { Background = Brush("#1B231F"), BorderBrush = Brush("#344039"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Child = panel };
    }

    private static SolidColorBrush Brush(string color) => (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
    internal static bool Show(Window owner, string message, bool confirm = false, bool error = false) => new ArchiveDialog(owner, message, confirm, error).ShowDialog() == true;
}
