using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Services;
using Windows.Graphics;

namespace PrayerTimes.App.Views;

/// <summary>
/// Always-on-top desktop mini widget: next prayer + live countdown.
/// Toggled from Settings, General. Drag to move; position is not persisted.
/// </summary>
public sealed class DesktopWidgetWindow : Window
{
    private readonly TextBlock _title = new()
    {
        FontSize = 13, Opacity = 0.85, Foreground = new SolidColorBrush(Colors.White),
    };
    private readonly TextBlock _main = new()
    {
        FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Foreground = new SolidColorBrush(Colors.White),
    };
    private readonly TextBlock _countdown = new()
    {
        FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 232, 197, 109)),
    };

    public DesktopWidgetWindow()
    {
        Title = AppInfo.AppName;
        var stack = new StackPanel { Spacing = 2, Padding = new Thickness(18, 14, 18, 14) };
        stack.Children.Add(_title);
        stack.Children.Add(_main);
        stack.Children.Add(_countdown);
        Content = new Border
        {
            Background = (Brush)Application.Current.Resources["BrandGreenBrush"],
            CornerRadius = new CornerRadius(12),
            Child = stack,
        };

        var appWindow = WindowHelpers.AppWindowOf(this);
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(false, false);
        }
        var scale = WindowHelpers.GetScale(this);
        appWindow.Resize(new SizeInt32((int)(280 * scale), (int)(118 * scale)));
        var workArea = DisplayArea.GetFromWindowId(
            appWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        appWindow.Move(new PointInt32(
            workArea.X + workArea.Width - (int)(300 * scale),
            workArea.Y + (int)(24 * scale)));

        AppServices.Scheduler.Tick += OnTick;
        Closed += (_, _) => AppServices.Scheduler.Tick -= OnTick;
        Refresh();
    }

    private void OnTick(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(Refresh);

    private void Refresh()
    {
        try
        {
            var settings = AppServices.Settings.Current;
            var loc = AppServices.Loc;
            var (nextPrayer, nextAt, _) = AppServices.Schedule.NextPrayer();
            _title.Text = loc.Get("home.nextPrayer");
            _main.Text = $"{loc.PrayerName(nextPrayer)} · " +
                TimeFormat.Format(nextAt, settings.Use24HourTime, loc.Culture);
            _countdown.Text = loc.Format("panel.countdown",
                TimeFormat.Countdown(nextAt - DateTimeOffset.Now,
                    settings.ShowSecondsInCountdown));
        }
        catch
        {
            _main.Text = AppInfo.AppName;
        }
    }
}
