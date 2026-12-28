using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;

namespace PrayerTimes.App.Helpers;

/// <summary>Window sizing/icon/backdrop helpers for the unpackaged WinUI windows.</summary>
public static class WindowHelpers
{
    public static IntPtr Handle(Window window) =>
        WinRT.Interop.WindowNative.GetWindowHandle(window);

    public static AppWindow AppWindowOf(Window window) =>
        AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(Handle(window)));

    /// <summary>Sets title, icon, Mica backdrop and a DPI-aware size, centred on screen.</summary>
    public static void Configure(Window window, string title, int widthDip, int heightDip, bool resizable = true)
    {
        window.Title = title;
        window.SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();

        var appWindow = AppWindowOf(window);
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath))
        {
            try { appWindow.SetIcon(iconPath); } catch { /* icon is cosmetic */ }
        }

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = resizable;
            presenter.IsMaximizable = resizable;
        }

        var scale = GetScale(window);
        var width = (int)(widthDip * scale);
        var height = (int)(heightDip * scale);
        appWindow.Resize(new SizeInt32(width, height));

        var workArea = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        appWindow.Move(new PointInt32(
            workArea.X + Math.Max(0, (workArea.Width - width) / 2),
            workArea.Y + Math.Max(0, (workArea.Height - height) / 2)));
    }

    public static double GetScale(Window window)
    {
        // XamlRoot rasterization scale is the reliable per-monitor DPI factor.
        return window.Content?.XamlRoot?.RasterizationScale ?? 1.0;
    }
}

/// <summary>
/// Converts a flag file path to an image source. Flags are SVG (data/flags/*.svg),
/// shown with SvgImageSource; PNG/JPG fall back to BitmapImage.
/// </summary>
public sealed class FlagImageConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not string path || !File.Exists(path)) return null;
        try
        {
            var uri = new Uri(path);
            return path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
                ? new SvgImageSource(uri)
                : new BitmapImage(uri);
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
