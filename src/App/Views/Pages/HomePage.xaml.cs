using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;

namespace PrayerTimes.App.Views.Pages;

/// <summary>Home: next prayer + live countdown, date/Hijri/location, today's six times.</summary>
public sealed partial class HomePage : Page
{
    private DateOnly _renderedDate;
    private PrayerName? _renderedNext;
    private List<Announcement> _banners = new();
    private int _bannerIndex;

    public HomePage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            AppServices.Scheduler.Tick += OnTick;
            AppServices.Loc.LanguageChanged += OnLanguageChanged;
            AppServices.Catalog.CatalogChanged += OnCatalogChanged;
            Refresh(force: true);
            RefreshBanners();
        };
        Unloaded += (_, _) =>
        {
            AppServices.Scheduler.Tick -= OnTick;
            AppServices.Loc.LanguageChanged -= OnLanguageChanged;
            AppServices.Catalog.CatalogChanged -= OnCatalogChanged;
        };
    }

    private void OnTick(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() => Refresh(force: false));

    private void OnLanguageChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            Refresh(force: true);
            RefreshBanners();
        });

    private void OnCatalogChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(RefreshBanners);

    // ---------------------------------------------------------- announcements

    /// <summary>
    /// Active, not-dismissed announcement banners for this country/language.
    /// The catalog is re-checked regularly, so a new banner appears and a
    /// deleted one disappears without an app update.
    /// </summary>
    private void RefreshBanners()
    {
        var settings = AppServices.Settings.Current;
        var now = DateTimeOffset.Now;
        _banners = AppServices.Catalog.Announcements
            .Where(a => a.IsActiveAt(now))
            .Where(a => !settings.DismissedAnnouncementIds.Contains(a.Id))
            .Where(a => !string.Equals(a.Type, "notification",
                StringComparison.OrdinalIgnoreCase))
            .Where(a => a.Cities.Count == 0 ||
                        (settings.CityName is not null &&
                         a.Cities.Contains(settings.CityName,
                             StringComparer.OrdinalIgnoreCase)))
            .Where(a => a.Countries.Count == 0 ||
                        (settings.CountryCode is not null &&
                         a.Countries.Contains(settings.CountryCode,
                             StringComparer.OrdinalIgnoreCase)))
            .Where(a => a.Languages.Count == 0 ||
                        a.Languages.Contains(AppServices.Loc.CurrentCode,
                            StringComparer.OrdinalIgnoreCase))
            .ToList();
        _bannerIndex = Math.Clamp(_bannerIndex, 0, Math.Max(0, _banners.Count - 1));
        ShowBanner();
    }

    private void ShowBanner()
    {
        if (_banners.Count == 0)
        {
            BannerCard.Visibility = Visibility.Collapsed;
            return;
        }
        var banner = _banners[_bannerIndex];
        var lang = AppServices.Loc.CurrentCode;
        BannerCard.Visibility = Visibility.Visible;
        BannerTitle.Text = banner.TitleFor(lang);
        BannerBody.Text = banner.BodyFor(lang);
        BannerBody.Visibility = string.IsNullOrWhiteSpace(BannerBody.Text)
            ? Visibility.Collapsed : Visibility.Visible;

        if (!string.IsNullOrWhiteSpace(banner.Image))
        {
            try
            {
                BannerImage.Source = new BitmapImage(new Uri(
                    SoundCatalogService.ResolvePlayerFileUrl(banner.Image)));
                BannerImage.Visibility = Visibility.Visible;
            }
            catch
            {
                BannerImage.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            BannerImage.Visibility = Visibility.Collapsed;
        }

        var label = banner.ButtonLabelFor(lang);
        BannerButton.Visibility = !string.IsNullOrWhiteSpace(banner.Link) &&
                                  !string.IsNullOrWhiteSpace(label)
            ? Visibility.Visible : Visibility.Collapsed;
        BannerButton.Content = label;

        var multiple = _banners.Count > 1;
        BannerPrev.Visibility = BannerNext.Visibility =
            multiple ? Visibility.Visible : Visibility.Collapsed;
        BannerDots.Children.Clear();
        if (multiple)
        {
            for (var i = 0; i < _banners.Count; i++)
            {
                BannerDots.Children.Add(new Ellipse
                {
                    Width = 8, Height = 8,
                    Fill = i == _bannerIndex
                        ? (Brush)Application.Current.Resources["BrandGreenBrush"]
                        : new SolidColorBrush(Colors.Gray) { Opacity = 0.4 },
                });
            }
        }
    }

    private void BannerPrev_Click(object sender, RoutedEventArgs e)
    {
        if (_banners.Count == 0) return;
        _bannerIndex = (_bannerIndex - 1 + _banners.Count) % _banners.Count;
        ShowBanner();
    }

    private void BannerNext_Click(object sender, RoutedEventArgs e)
    {
        if (_banners.Count == 0) return;
        _bannerIndex = (_bannerIndex + 1) % _banners.Count;
        ShowBanner();
    }

    private void BannerClose_Click(object sender, RoutedEventArgs e)
    {
        if (_banners.Count == 0) return;
        var settings = AppServices.Settings.Current;
        settings.DismissedAnnouncementIds.Add(_banners[_bannerIndex].Id);
        AppServices.Settings.Save();
        RefreshBanners(); // closed banner never comes back
    }

    private async void BannerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_banners.Count == 0) return;
        var link = _banners[_bannerIndex].Link;
        if (!string.IsNullOrWhiteSpace(link) &&
            Uri.TryCreate(link, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            await Launcher.LaunchUriAsync(uri);
        }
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

            NextPrayerText.Text = loc.PrayerName(nextPrayer) +
                (isTomorrow ? $" ({loc.Get("panel.tomorrow")})" : "");
            NextTimeText.Text = TimeFormat.Format(nextAt, settings.Use24HourTime, loc.Culture);
            CountdownText.Text = loc.Format("panel.countdown",
                TimeFormat.Countdown(nextAt - DateTimeOffset.Now, settings.ShowSecondsInCountdown));

            DateText.Text = schedule.NowAtLocation
                .ToString("dddd, d MMMM yyyy", loc.Culture);
            HijriText.Visibility = settings.ShowHijriDate
                ? Visibility.Visible : Visibility.Collapsed;
            HijriText.Text = HijriDate.Format(
                schedule.NowAtLocation, settings.HijriAdjustmentDays, loc);
            LocationText.Text = settings.LocationDisplay;
            RefreshRamadan(today, settings, loc);
            RefreshExtraTimes(today, settings, loc);
            RefreshTracker(today.Date, settings, loc);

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

    /// <summary>Ramadan card: sehri/iftar during Ramadan, otherwise a
    /// countdown to the next Ramadan (Umm al-Qura, same adjustment).</summary>
    private void RefreshRamadan(PrayerDay today, AppSettings settings,
        LocalizationService loc)
    {
        try
        {
            var calendar = new System.Globalization.UmAlQuraCalendar();
            var adjustment = Math.Clamp(settings.HijriAdjustmentDays, -2, 2);
            var date = today.Date.ToDateTime(TimeOnly.MinValue).AddDays(adjustment);
            RamadanCard.Visibility = Visibility.Visible;
            RamadanTitle.Text = loc.Get("home.ramadan.title");
            if (calendar.GetMonth(date) == 9)
            {
                _trackerLoading = true;
                FastedTodayCheck.Visibility = Visibility.Visible;
                FastedTodayCheck.IsChecked = settings.FastingLog.Contains(
                    today.Date.ToString("yyyy-MM-dd"));
                _trackerLoading = false;
                string Time(PrayerName prayer) =>
                    today.Times.TryGetValue(prayer, out var at)
                        ? TimeFormat.Format(at, settings.Use24HourTime, loc.Culture)
                        : "—";
                RamadanBody.Text = loc.Format("home.ramadan.sehriIftar",
                    Time(PrayerName.Fajr), Time(PrayerName.Maghrib));
            }
            else
            {
                var days = 0;
                var probe = date;
                while (calendar.GetMonth(probe) != 9 && days < 400)
                {
                    probe = probe.AddDays(1);
                    days++;
                }
                RamadanBody.Text = loc.Format("home.ramadan.countdown", days);
            }
        }
        catch
        {
            RamadanCard.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Tahajjud (last third of the night) and Islamic midnight,
    /// from today's Maghrib to tomorrow's Fajr.</summary>
    private void RefreshExtraTimes(PrayerDay today, AppSettings settings,
        LocalizationService loc)
    {
        try
        {
            if (!today.Times.TryGetValue(PrayerName.Maghrib, out var maghrib))
            {
                ExtraTimesText.Text = "";
                return;
            }
            var tomorrow = AppServices.Schedule.GetDay(today.Date.AddDays(1));
            if (!tomorrow.Times.TryGetValue(PrayerName.Fajr, out var fajr))
            {
                ExtraTimesText.Text = "";
                return;
            }
            var night = fajr - maghrib;
            var midnight = maghrib + TimeSpan.FromTicks(night.Ticks / 2);
            var tahajjud = maghrib + TimeSpan.FromTicks(night.Ticks * 2 / 3);
            string F(DateTimeOffset at) =>
                TimeFormat.Format(at, settings.Use24HourTime, loc.Culture);
            ExtraTimesText.Text = loc.Format("home.extraTimes",
                F(tahajjud), F(midnight));
        }
        catch
        {
            ExtraTimesText.Text = "";
        }
    }

    // ---------------------------------------------------------- tracker

    private static readonly PrayerName[] TrackedPrayers =
    {
        PrayerName.Fajr, PrayerName.Dhuhr, PrayerName.Asr,
        PrayerName.Maghrib, PrayerName.Isha,
    };

    private bool _trackerLoading;

    private void RefreshTracker(DateOnly today, AppSettings settings,
        LocalizationService loc)
    {
        _trackerLoading = true;
        TrackerPanel.Children.Clear();
        var key = today.ToString("yyyy-MM-dd");
        var done = settings.PrayerLog.TryGetValue(key, out var list)
            ? list : new List<string>();
        foreach (var prayer in TrackedPrayers)
        {
            var check = new CheckBox
            {
                Content = loc.PrayerName(prayer),
                IsChecked = done.Contains(prayer.ToString()),
                Tag = prayer,
                MinWidth = 110,
            };
            check.Checked += Tracker_Changed;
            check.Unchecked += Tracker_Changed;
            TrackerPanel.Children.Add(check);
        }
        // Streak: consecutive full days ending today (or yesterday).
        var streak = 0;
        var probe = FullDay(today, settings) ? today : today.AddDays(-1);
        while (FullDay(probe, settings))
        {
            streak++;
            probe = probe.AddDays(-1);
        }
        StreakText.Text = loc.Format("home.streak", streak);
        var weekDone = 0;
        for (var i = 0; i < 7; i++)
        {
            var dayKey = today.AddDays(-i).ToString("yyyy-MM-dd");
            if (settings.PrayerLog.TryGetValue(dayKey, out var dayList))
                weekDone += TrackedPrayers.Count(p => dayList.Contains(p.ToString()));
        }
        TrackerWeekText.Text = loc.Format("home.trackerWeek", weekDone, 35);
        _trackerLoading = false;
    }

    private static bool FullDay(DateOnly date, AppSettings settings) =>
        settings.PrayerLog.TryGetValue(date.ToString("yyyy-MM-dd"), out var list) &&
        TrackedPrayers.All(p => list.Contains(p.ToString()));

    private void Tracker_Changed(object sender, RoutedEventArgs e)
    {
        if (_trackerLoading || sender is not CheckBox { Tag: PrayerName prayer } check)
            return;
        var settings = AppServices.Settings.Current;
        var key = AppServices.Schedule.NowAtLocation.ToString("yyyy-MM-dd");
        if (!settings.PrayerLog.TryGetValue(key, out var list))
            settings.PrayerLog[key] = list = new List<string>();
        if (check.IsChecked == true)
        {
            if (!list.Contains(prayer.ToString())) list.Add(prayer.ToString());
        }
        else
        {
            list.Remove(prayer.ToString());
        }
        AppServices.Settings.Save();
        RefreshTracker(DateOnly.FromDateTime(
            AppServices.Schedule.NowAtLocation.DateTime), settings, AppServices.Loc);
    }

    private void FastedToday_Changed(object sender, RoutedEventArgs e)
    {
        if (_trackerLoading) return;
        var settings = AppServices.Settings.Current;
        var key = AppServices.Schedule.NowAtLocation.ToString("yyyy-MM-dd");
        if (FastedTodayCheck.IsChecked == true)
        {
            if (!settings.FastingLog.Contains(key)) settings.FastingLog.Add(key);
        }
        else
        {
            settings.FastingLog.Remove(key);
        }
        AppServices.Settings.Save();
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
            TimesPanel.Children.Add(Row(loc.PrayerName(prayer),
                TimeFormat.Format(at, settings.Use24HourTime, loc.Culture), isNext));

            if (prayer == PrayerName.Sunrise && settings.ShowIshraq &&
                AppServices.Schedule.IshraqTime is { } ishraq)
            {
                TimesPanel.Children.Add(Row(loc.Get("prayer.ishraq"),
                    TimeFormat.Format(ishraq, settings.Use24HourTime, loc.Culture),
                    isNext: false, muted: true));
            }
        }
    }

    private static Border Row(string name, string time, bool isNext, bool muted = false)
    {
        var grid = new Grid { Padding = new Thickness(12, 10, 12, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var nameText = new TextBlock
        {
            Text = name,
            FontSize = 15,
            FontWeight = isNext ? FontWeights.SemiBold : FontWeights.Normal,
            Opacity = muted ? 0.65 : 1.0,
        };
        var timeText = new TextBlock
        {
            Text = time,
            FontSize = 15,
            FontWeight = isNext ? FontWeights.SemiBold : FontWeights.Normal,
            Opacity = muted ? 0.65 : 1.0,
        };
        if (isNext)
        {
            nameText.Foreground = new SolidColorBrush(Colors.White);
            timeText.Foreground = new SolidColorBrush(Colors.White);
        }
        Grid.SetColumn(timeText, 1);
        grid.Children.Add(nameText);
        grid.Children.Add(timeText);

        return new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = isNext
                ? (Brush)Application.Current.Resources["BrandGreenBrush"]
                : null,
            Child = grid,
        };
    }
}
