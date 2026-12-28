using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;
using Windows.Graphics;

namespace PrayerTimes.App.Views;

/// <summary>
/// The tray panel: today's six times, next prayer highlighted, live countdown,
/// date, city and calculation method — the macOS menu-bar panel, as a flyout-style
/// window anchored above the taskbar. Hides when it loses focus.
/// </summary>
public sealed partial class PanelWindow : Window
{
    private const int PanelWidthDip = 340;
    private const int PanelHeightDip = 600;

    private DateOnly _renderedDate;
    private PrayerName? _renderedNext;

    public new bool Visible { get; private set; }

    public PanelWindow()
    {
        InitializeComponent();
        Title = AppInfo.AppName;
        SystemBackdrop = new DesktopAcrylicBackdrop();

        var appWindow = WindowHelpers.AppWindowOf(this);
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
            presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        }
        appWindow.IsShownInSwitchers = false;

        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated && Visible)
                HidePanel();
        };
        Closed += (_, _) => AppServices.Scheduler.Tick -= OnTick;
        AppServices.Scheduler.Tick += OnTick;
        AppServices.Audio.PlaybackStateChanged += (_, _) =>
            DispatcherQueue.TryEnqueue(UpdateStopButton);
    }

    public void ShowPanel()
    {
        PositionAboveTaskbar();
        Visible = true;
        Activate();
        Refresh(force: true);
        UpdateStopButton();
    }

    public void HidePanel()
    {
        Visible = false;
        WindowHelpers.AppWindowOf(this).Hide();
    }

    private void PositionAboveTaskbar()
    {
        var appWindow = WindowHelpers.AppWindowOf(this);
        var scale = WindowHelpers.GetScale(this);
        var workArea = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var margin = (int)(12 * scale);
        var width = Math.Min((int)(PanelWidthDip * scale), workArea.Width - 2 * margin);
        var height = Math.Min((int)(PanelHeightDip * scale), workArea.Height - 2 * margin);
        appWindow.Resize(new SizeInt32(width, height));

        // Bottom-right of the work area (above the taskbar, next to the tray).
        // RTL layouts mirror to the bottom-left, where the tray sits in RTL Windows.
        var x = AppServices.Loc.IsRtl
            ? workArea.X + margin
            : workArea.X + workArea.Width - width - margin;
        var y = workArea.Y + workArea.Height - height - margin;
        appWindow.Move(new PointInt32(x, y));
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (Visible) Refresh(force: false);
    }

    private void Refresh(bool force)
    {
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;
        var schedule = AppServices.Schedule;

        try
        {
            var today = schedule.Today;
            var (nextPrayer, nextAt, isTomorrow) = schedule.NextPrayer();
            var remaining = nextAt - DateTimeOffset.Now;

            DateText.Text = schedule.NowAtLocation
                .ToString("dddd, d MMMM yyyy", loc.Culture).ToUpper(loc.Culture);
            HijriText.Visibility = settings.ShowHijriDate
                ? Visibility.Visible : Visibility.Collapsed;
            HijriText.Text = HijriDate.Format(
                schedule.NowAtLocation, settings.HijriAdjustmentDays, loc);
            LocationText.Text = settings.LocationDisplay;
            NextPrayerText.Text = loc.PrayerName(nextPrayer) +
                (isTomorrow ? $" ({loc.Get("panel.tomorrow")})" : "");
            NextTimeText.Text = TimeFormat.Format(nextAt, settings.Use24HourTime, loc.Culture);
            // Countdown mode (parity): next prayer or current waqt remaining.
            if (settings.CountdownMode == CountdownMode.CurrentWaqt &&
                schedule.CurrentWaqt() is { } waqt)
            {
                CountdownText.Text = loc.Format("panel.waqtLeft",
                    loc.PrayerName(waqt.Prayer),
                    TimeFormat.UnitsCountdown(waqt.EndsAt - DateTimeOffset.Now));
            }
            else
            {
                CountdownText.Text = loc.Format("panel.countdown",
                    TimeFormat.Countdown(remaining, settings.ShowSecondsInCountdown));
            }
            MethodText.Text =
                CalculationMethods.ById(settings.CalculationMethodId).DisplayName + "\n" +
                $"{settings.Latitude:F4}, {settings.Longitude:F4}  •  {settings.TimeZoneId}";

            if (force || _renderedDate != today.Date || _renderedNext != nextPrayer)
            {
                _renderedDate = today.Date;
                _renderedNext = nextPrayer;
                BuildRows(today, nextPrayer, isTomorrow);
            }
        }
        catch
        {
            CountdownText.Text = loc.Get("panel.unavailable");
        }
    }

    private void BuildRows(PrayerDay today, PrayerName nextPrayer, bool nextIsTomorrow)
    {
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;
        TimesPanel.Children.Clear();

        foreach (var prayer in Enum.GetValues<PrayerName>())
        {
            if (!today.Times.TryGetValue(prayer, out var at)) continue;
            var isNext = prayer == nextPrayer && !nextIsTomorrow;
            var isPast = at <= DateTimeOffset.Now;

            var grid = new Grid { Padding = new Thickness(12, 8, 12, 8) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iqamahMinutes = prayer == PrayerName.Sunrise
                ? 0
                : settings.For(prayer).EffectiveIqamahMinutes(settings);
            var nameText = loc.PrayerName(prayer) + (iqamahMinutes > 0
                ? "  ·  " + loc.Format("panel.iqamahAt",
                    TimeFormat.Format(at.AddMinutes(iqamahMinutes), settings.Use24HourTime, loc.Culture))
                : "");
            var name = new TextBlock
            {
                Text = nameText,
                FontSize = 15,
                FontWeight = isNext ? Microsoft.UI.Text.FontWeights.SemiBold
                                    : Microsoft.UI.Text.FontWeights.Normal,
                Opacity = isPast && !isNext ? 0.55 : 1.0,
            };
            var time = new TextBlock
            {
                Text = TimeFormat.Format(at, settings.Use24HourTime, loc.Culture),
                FontSize = 15,
                FontWeight = isNext ? Microsoft.UI.Text.FontWeights.SemiBold
                                    : Microsoft.UI.Text.FontWeights.Normal,
                Opacity = isPast && !isNext ? 0.55 : 1.0,
            };
            Grid.SetColumn(time, 1);
            grid.Children.Add(name);
            grid.Children.Add(time);

            var row = new Border
            {
                Child = grid,
                CornerRadius = new CornerRadius(8),
                Background = isNext
                    ? (Brush)Application.Current.Resources["BrandGreenBrush"]
                    : new SolidColorBrush(Colors.Transparent),
            };
            if (isNext)
            {
                name.Foreground = new SolidColorBrush(Colors.White);
                time.Foreground = new SolidColorBrush(Colors.White);
            }
            if (isNext)
            {
                // Countdown chip next to the highlighted prayer (parity).
                var chip = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = (Brush)Application.Current.Resources["BrandGoldBrush"],
                    Padding = new Thickness(8, 2, 8, 2),
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = TimeFormat.UnitsCountdown(at - DateTimeOffset.Now),
                        FontSize = 11,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = new SolidColorBrush(Colors.Black),
                    },
                };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(chip, 2);
                grid.Children.Add(chip);
            }
            TimesPanel.Children.Add(row);

            // Optional Ishraq row right after Sunrise (parity; never highlighted).
            if (prayer == PrayerName.Sunrise && settings.ShowIshraq &&
                AppServices.Schedule.IshraqTime is { } ishraq)
            {
                var ishraqGrid = new Grid { Padding = new Thickness(12, 8, 12, 8) };
                ishraqGrid.ColumnDefinitions.Add(
                    new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                ishraqGrid.ColumnDefinitions.Add(
                    new ColumnDefinition { Width = GridLength.Auto });
                var ishraqName = new TextBlock
                {
                    Text = loc.Get("prayer.ishraq"), FontSize = 15, Opacity = 0.8,
                };
                var ishraqTime = new TextBlock
                {
                    Text = TimeFormat.Format(ishraq, settings.Use24HourTime, loc.Culture),
                    FontSize = 15, Opacity = 0.8,
                };
                Grid.SetColumn(ishraqTime, 1);
                ishraqGrid.Children.Add(ishraqName);
                ishraqGrid.Children.Add(ishraqTime);
                TimesPanel.Children.Add(new Border
                {
                    Child = ishraqGrid,
                    CornerRadius = new CornerRadius(8),
                });
            }
        }
    }

    private void UpdateStopButton()
    {
        StopButton.Visibility = AppServices.Audio.IsPlaying
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (AppServices.Audio.IsPlaying)
            StopButtonText.Text = AppServices.Loc.Format("panel.stopAdhanNamed",
                AppServices.Audio.NowPlayingLabel ?? "");
    }

    private void StopButton_Click(object sender, RoutedEventArgs e) => AppServices.Audio.Stop();

    private async void UpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        var loc = AppServices.Loc;
        var status = await AppServices.Updates.CheckAndDownloadAsync(manual: true);
        AppServices.Tray.ShowBalloon(AppInfo.AppName, status switch
        {
            "upToDate" => loc.Get("update.upToDate"),
            "downloaded" => loc.Format("update.ready.body",
                AppServices.Updates.PendingVersion ?? ""),
            "notInstalled" => loc.Get("update.notInstalled"),
            "busy" => loc.Get("update.checking"),
            _ => loc.Get("update.failed"),
        });
    }

    private void QuitButton_Click(object sender, RoutedEventArgs e) =>
        AppServices.QuitApp?.Invoke();

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        HidePanel();
        AppServices.OpenSettings?.Invoke(null);
    }
}
