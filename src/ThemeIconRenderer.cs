using System.Globalization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HorizonArchive;

// Recolors the alpha mask of the user's logo; color is CSS #RRGGBBAA.
internal static class ThemeIconRenderer
{
    private static readonly BitmapSource Mask = LoadMask();

    private static BitmapSource LoadMask()
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri("pack://application:,,,/Assets/HorizonArchive.png", UriKind.Absolute);
        image.DecodePixelWidth = 64;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        var mask = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        mask.Freeze();
        return mask;
    }

    internal static BitmapSource Render(string color)
    {
        if (color.Length != 9 || color[0] != '#' || !uint.TryParse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgba))
            throw new ArgumentException("Invalid icon color.", nameof(color));
        byte r = (byte)(rgba >> 24), g = (byte)(rgba >> 16), b = (byte)(rgba >> 8), a = (byte)rgba;
        int stride = Mask.PixelWidth * 4;
        byte[] pixels = new byte[stride * Mask.PixelHeight];
        Mask.CopyPixels(pixels, stride, 0);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = b; pixels[i + 1] = g; pixels[i + 2] = r;
            pixels[i + 3] = (byte)((pixels[i + 3] * a + 127) / 255);
        }
        var result = BitmapSource.Create(Mask.PixelWidth, Mask.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }
}
