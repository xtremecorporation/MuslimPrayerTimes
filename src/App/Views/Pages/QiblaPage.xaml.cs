using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PrayerCore;
using PrayerTimes.App.Services;
using Windows.Foundation;

namespace PrayerTimes.App.Views.Pages;

/// <summary>
/// Qibla: great-circle bearing + distance to the Kaaba from the saved location,
/// drawn as a compass (true north up, gold needle + marker at the bearing).
/// </summary>
public sealed partial class QiblaPage : Page
{
    public QiblaPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            AppServices.Settings.SettingsChanged += OnSettingsChanged;
            AppServices.Loc.LanguageChanged += OnSettingsChanged;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            AppServices.Settings.SettingsChanged -= OnSettingsChanged;
            AppServices.Loc.LanguageChanged -= OnSettingsChanged;
        };
    }

    private void OnSettingsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(Refresh);

    private void Refresh()
    {
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;
        var here = new Coordinates(settings.Latitude, settings.Longitude);
        var bearing = Qibla.BearingDegrees(here);
        var distance = Qibla.DistanceKilometers(here);

        BearingText.Text = loc.Format("qibla.bearing", bearing.ToString("0", loc.Culture));
        DistanceText.Text = loc.Format("qibla.distance",
            distance.ToString("N0", loc.Culture));
        FromText.Text = loc.Format("qibla.from", settings.LocationDisplay);
        DrawCompass(bearing);
    }

    private void DrawCompass(double bearing)
    {
        var loc = AppServices.Loc;
        Compass.Children.Clear();
        const double size = 340;
        const double center = size / 2;
        const double radius = 148;

        var green = (Brush)Application.Current.Resources["BrandGreenBrush"];
        var gold = (Brush)Application.Current.Resources["BrandGoldBrush"];
        var stroke = new SolidColorBrush(Colors.Gray) { Opacity = 0.45 };

        // Outer ring + inner ring.
        Compass.Children.Add(new Ellipse
        {
            Width = radius * 2, Height = radius * 2,
            Stroke = stroke, StrokeThickness = 1.5,
        });
        var inner = new Ellipse
        {
            Width = radius * 1.55, Height = radius * 1.55,
            Stroke = stroke, StrokeThickness = 1, Opacity = 0.6,
        };
        Canvas.SetLeft(inner, center - radius * 0.775);
        Canvas.SetTop(inner, center - radius * 0.775);
        Compass.Children.Add(inner);

        // Degree ticks every 15 degrees, longer at the cardinal points.
        for (var deg = 0; deg < 360; deg += 15)
        {
            var cardinal = deg % 90 == 0;
            var innerR = radius - (cardinal ? 16 : 9);
            var (x1, y1) = PointAt(center, innerR, deg);
            var (x2, y2) = PointAt(center, radius - 2, deg);
            Compass.Children.Add(new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                Stroke = stroke, StrokeThickness = cardinal ? 2 : 1,
            });
        }

        // Cardinal labels.
        foreach (var (deg, key) in new[]
                 { (0, "compass.n"), (90, "compass.e"), (180, "compass.s"), (270, "compass.w") })
        {
            var (x, y) = PointAt(center, radius - 34, deg);
            var label = new TextBlock
            {
                Text = loc.Get(key),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Width = 48,
                TextAlignment = TextAlignment.Center,
            };
            Canvas.SetLeft(label, x - 24);
            Canvas.SetTop(label, y - 10);
            Compass.Children.Add(label);
        }

        // Qibla needle (gold) + Kaaba marker at the rim.
        var (tipX, tipY) = PointAt(center, radius - 22, bearing);
        var (tailX, tailY) = PointAt(center, 34, bearing + 180);
        Compass.Children.Add(new Line
        {
            X1 = tailX, Y1 = tailY, X2 = tipX, Y2 = tipY,
            Stroke = gold, StrokeThickness = 5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        });
        var (markX, markY) = PointAt(center, radius - 22, bearing);
        var marker = new Border
        {
            Width = 26, Height = 26,
            CornerRadius = new CornerRadius(6),
            Background = green,
            BorderBrush = gold,
            BorderThickness = new Thickness(2),
            Child = new FontIcon
            {
                Glyph = "\uE80F", // Home (Kaaba marker)
                FontSize = 13,
                Foreground = new SolidColorBrush(Colors.White),
            },
        };
        Canvas.SetLeft(marker, markX - 13);
        Canvas.SetTop(marker, markY - 13);
        Compass.Children.Add(marker);

        // Centre hub.
        var hub = new Ellipse { Width = 14, Height = 14, Fill = green };
        Canvas.SetLeft(hub, center - 7);
        Canvas.SetTop(hub, center - 7);
        Compass.Children.Add(hub);
    }

    /// <summary>Point at a compass bearing (0 = up/north, clockwise).</summary>
    private static (double X, double Y) PointAt(double center, double radius, double bearingDeg)
    {
        var rad = bearingDeg * Math.PI / 180.0;
        return (center + radius * Math.Sin(rad), center - radius * Math.Cos(rad));
    }
}
