using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HorizonArchive;

internal sealed class CarDetailsWindow : Window
{
    private readonly GarageReader.GarageEntry car;
    private readonly StackPanel upgrades = new();
    private readonly Image preview = new() { Height = 190, Stretch = Stretch.Uniform };

    internal CarDetailsWindow(GarageReader.GarageEntry car)
    {
        this.car = car;
        Title = car.Name; Width = 680; Height = 720; MinWidth = 480; MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(20, 28, 24));
        Foreground = Brushes.White;
        var root = new DockPanel { Margin = new Thickness(20) };
        var close = new Button { Content = "Закрыть", Padding = new Thickness(16, 8, 16, 8), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 12) };
        close.Click += (_, _) => Close(); DockPanel.SetDock(close, Dock.Top); root.Children.Add(close);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = car.Name, FontSize = 21, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = $"{car.Class}  ·  {car.Pi?.ToString() ?? "—"} PI ≈", Margin = new Thickness(0, 10, 0, 8), FontWeight = FontWeights.Bold });
        content.Children.Add(preview);
        content.Children.Add(new TextBlock { Text = "Установленные улучшения", FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 12) });
        content.Children.Add(upgrades);
        if (car.Upgrades.Count == 0) upgrades.Children.Add(new TextBlock { Text = "Нештатные улучшения не обнаружены.", TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = "Названия и изображения подобраны по типу и уровню детали; они могут не отражать конкретную модель. PI рассчитан приблизительно.", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightGray, Margin = new Thickness(0, 16, 0, 0) });
        scroll.Content = content; root.Children.Add(scroll); Content = root;
        Loaded += async (_, _) => await LoadImages();
    }

    private async Task LoadImages()
    {
        var rows = new List<(GarageMetadata.Upgrade Part, Image Image)>();
        foreach (var part in car.Upgrades)
        {
            var image = new Image { Width = 76, Height = 58, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 12, 0) };
            var text = new TextBlock { Text = part.Display, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = true };
            DockPanel.SetDock(image, Dock.Left); row.Children.Add(image); row.Children.Add(text);
            upgrades.Children.Add(row); rows.Add((part, image));
        }
        preview.Source = await Task.Run(() => GameImages.Car(car));
        foreach (var (part, image) in rows)
        {
            if (!IsVisible) break;
            image.Source = await Task.Run(() => GameImages.Upgrade(part.IconPath));
        }
    }
}
