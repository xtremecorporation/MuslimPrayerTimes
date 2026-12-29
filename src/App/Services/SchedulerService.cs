using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Models;

namespace PrayerTimes.App.Services;

/// <summary>
/// The heartbeat: a 1-second UI-thread timer that
///  - fires reminder / prayer-time / iqamah alerts (toast + sound) exactly on time,
///  - refreshes the tray icon/tooltip and the panel countdown (via <see cref="Tick"/>),
///  - notices sleep/wake (PowerModeChanged), clock and timezone changes and recalculates,
///  - after wake/late start, shows one "missed prayer" notice instead of playing a
///    late adhan out of nowhere.
/// </summary>
public sealed class SchedulerService
{
    private readonly SettingsService _settings;
    private readonly PrayerScheduleService _schedule;
    private readonly SoundCatalogService _catalog;
    private readonly AudioService _audio;
    private readonly NotificationService _notifications;
    private readonly LocalizationService _loc;
    private readonly DispatcherQueue _dispatcher;

    private DispatcherQueueTimer? _timer;
    private DateTimeOffset _lastTick = DateTimeOffset.Now;
    private string _lastTimeZoneId = TimeZoneInfo.Local.Id;
    private readonly HashSet<string> _fired = new();

    /// <summary>Every second: tray/panel refresh hook.</summary>
    public event EventHandler? Tick;

    /// <summary>An alert just fired (panel highlight etc.).</summary>
    public event EventHandler<AlertEvent>? AlertFired;

    public SchedulerService(
        SettingsService settings,
        PrayerScheduleService schedule,
        SoundCatalogService catalog,
        AudioService audio,
        NotificationService notifications,
        LocalizationService loc,
        DispatcherQueue dispatcher)
    {
        _settings = settings;
        _schedule = schedule;
        _catalog = catalog;
        _audio = audio;
        _notifications = notifications;
        _loc = loc;
        _dispatcher = dispatcher;
    }

    public void Start()
    {
        _lastTick = DateTimeOffset.Now;
        try { CheckMissedPrayers(_settings.Current.LastSeenUtc); }
        catch (Exception ex) { CrashLog.Log("Scheduler.CheckMissedPrayers", ex); }
        TouchLastSeen();

        _timer = _dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        try
        {
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.TimeChanged += OnTimeChanged;
        }
        catch (Exception ex) { CrashLog.Log("Scheduler.SystemEvents", ex); }
        _settings.SettingsChanged += OnSettingsChanged;
    }

    public void Stop()
    {
        _timer?.Stop();
        try
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.TimeChanged -= OnTimeChanged;
        }
        catch { /* shutting down */ }
        _settings.SettingsChanged -= OnSettingsChanged;
        TouchLastSeen(save: true);
    }

    private void OnTick()
    {
        var now = DateTimeOffset.Now;

        // Timezone changed under us (travel / Windows setting): recalculate everything.
        if (!string.Equals(TimeZoneInfo.Local.Id, _lastTimeZoneId, StringComparison.Ordinal))
        {
            _lastTimeZoneId = TimeZoneInfo.Local.Id;
            TimeZoneInfo.ClearCachedData();
            _schedule.Invalidate();
            _fired.Clear();
        }

        // A long gap between ticks means the PC slept (or the clock jumped): treat the
        // prayers in between as missed instead of firing their adhan late.
        if (now - _lastTick > TimeSpan.FromMinutes(3))
            CheckMissedPrayers(_lastTick);
        else
            FireDueAlerts(_lastTick, now);

        _lastTick = now;
        if (now.Second == 0) TouchLastSeen();
        Tick?.Invoke(this, EventArgs.Empty);
    }

    private void FireDueAlerts(DateTimeOffset from, DateTimeOffset to)
    {
        IReadOnlyList<AlertEvent> due;
        try
        {
            due = _schedule.UpcomingAlerts(from.AddSeconds(-1), to);
        }
        catch
        {
            return; // calculation hiccup (extreme latitude etc.) — next tick retries
        }

        foreach (var alert in due)
        {
            var key = $"{alert.Prayer}|{alert.Kind}|{alert.FireAt:yyyy-MM-dd HH:mm}";
            if (!_fired.Add(key)) continue;
            Fire(alert);
        }

        // Keep the fired-set small.
        if (_fired.Count > 200) _fired.Clear();
    }

    private void Fire(AlertEvent alert)
    {
        var settings = _settings.Current;
        var prayerSettings = settings.For(alert.Prayer);
        var prayerName = _loc.PrayerName(alert.Prayer);
        var timeText = TimeFormat.Format(alert.PrayerAt, settings.Use24HourTime, _loc.Culture);

        var (title, body) = alert.Kind switch
        {
            AlertKind.Reminder => (
                _loc.Format("alert.reminder.title", prayerName),
                _loc.Format("alert.reminder.body", prayerName, timeText,
                    prayerSettings.EffectiveReminderMinutes(settings))),
            AlertKind.Iqamah => (
                _loc.Format("alert.iqamah.title", prayerName),
                _loc.Format("alert.iqamah.body", prayerName, timeText)),
            _ => (
                _loc.Format("alert.prayer.title", prayerName),
                _loc.Format("alert.prayer.body", prayerName, timeText,
                    settings.LocationDisplay)),
        };

        // Sound: prayer-time uses the effective (override/inherit/adhan) sound;
        // reminder/iqamah use their category defaults unless overridden.
        // Sunrise never plays adhan (parity).
        var category = SoundCategories.For(alert.Prayer, alert.Kind);
        var choice = alert.Kind == AlertKind.PrayerTime
            ? prayerSettings.EffectivePrayerSound(settings, alert.Prayer)
            : prayerSettings.SoundOverride ?? settings.DefaultSound;
        var wantsSound = alert.Kind switch
        {
            AlertKind.PrayerTime => alert.Prayer != PrayerName.Sunrise &&
                (prayerSettings.Adhan || settings.DefaultPlayFullAdhan ||
                 prayerSettings.SoundOverride is not null || prayerSettings.Notify),
            _ => true,
        };
        var played = false;
        if (wantsSound && settings.QuietAdhanWhenFullscreen && IsFullscreenBusy())
        {
            // Meeting/game/presentation in front: notification only.
            wantsSound = false;
            CrashLog.Milestone(
                $"Alert {alert.Prayer} {alert.Kind}: quiet (fullscreen busy)");
        }
        if (wantsSound && choice.Source != SoundSource.Silent)
        {
            var path = _catalog.ResolvePlayablePath(choice, category);
            played = _audio.Play(path, title, prayerSettings.Volume, prayerSettings.FadeInSeconds);
            CrashLog.Milestone(
                $"Alert {alert.Prayer} {alert.Kind}: sound={choice.Id ?? choice.Source.ToString()} " +
                $"path={path ?? "(none)"} played={played} volume={prayerSettings.Volume:0.00}");
        }

        var wantsToast = settings.ToastNotificationsEnabled &&
            (alert.Kind != AlertKind.PrayerTime || prayerSettings.Notify);
        if (wantsToast)
            _notifications.Show(title, body, $"alert-{alert.Prayer}-{alert.Kind}", withStopButton: played);
        else if (!played && choice.Source != SoundSource.Silent && prayerSettings.Notify)
            _notifications.FallbackBalloon?.Invoke(title, body);

        // Focus Mode overlay at prayer time (parity 3.5).
        if (alert.Kind == AlertKind.PrayerTime && settings.FocusEnabled &&
            FocusApplies(settings.FocusTrigger, alert.Prayer))
        {
            AppServices.ShowFocus?.Invoke(alert.Prayer, settings.FocusDurationMinutes);
        }

        AlertFired?.Invoke(this, alert);
    }

    /// <summary>
    /// Prayers whose time passed while the PC was asleep/off (or the app was closed):
    /// one summary toast, no late adhan. Only prayer-time alerts count, and only
    /// within the last 12 hours so a first install does not report ancient history.
    /// </summary>
    private void CheckMissedPrayers(DateTimeOffset? since)
    {
        var now = DateTimeOffset.Now;
        if (since is null || !_settings.Current.NotifyMissedPrayers) return;
        if (now - since.Value < TimeSpan.FromMinutes(3)) return;
        if (now - since.Value > TimeSpan.FromHours(12)) return;

        try
        {
            var missed = _schedule.UpcomingAlerts(since.Value, now)
                .Where(a => a.Kind == AlertKind.PrayerTime)
                .ToList();
            if (missed.Count == 0) return;

            var names = string.Join(", ", missed.Select(a =>
                $"{_loc.PrayerName(a.Prayer)} {TimeFormat.Format(a.PrayerAt, _settings.Current.Use24HourTime, _loc.Culture)}"));
            var title = _loc.Get("alert.missed.title");
            var body = _loc.Format("alert.missed.body", names);
            if (_settings.Current.ToastNotificationsEnabled)
                _notifications.Show(title, body, "missed-prayers");
            else
                _notifications.FallbackBalloon?.Invoke(title, body);
        }
        catch
        {
            // Missed-prayer notice is best-effort.
        }
    }

    public static bool FocusApplies(FocusTrigger trigger, PrayerName prayer) => trigger switch
    {
        FocusTrigger.Obligatory => prayer != PrayerName.Sunrise,
        FocusTrigger.AllPrayerTimes => true,
        FocusTrigger.FajrAndIshaOnly => prayer is PrayerName.Fajr or PrayerName.Isha,
        _ => false,
    };

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume) return;
        _dispatcher.TryEnqueue(() =>
        {
            TimeZoneInfo.ClearCachedData();
            _schedule.Invalidate();
            CheckMissedPrayers(_lastTick);
            _lastTick = DateTimeOffset.Now;
            Tick?.Invoke(this, EventArgs.Empty);
        });
    }

    private void OnTimeChanged(object? sender, EventArgs e)
    {
        _dispatcher.TryEnqueue(() =>
        {
            TimeZoneInfo.ClearCachedData();
            _schedule.Invalidate();
            _fired.Clear();
            _lastTick = DateTimeOffset.Now;
            Tick?.Invoke(this, EventArgs.Empty);
        });
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        // New location/method/alerts take effect from the next tick; already-fired
        // alerts stay fired so toggling a setting never replays an adhan.
        _schedule.Invalidate();
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    /// <summary>True while a fullscreen app, game or presentation is in
    /// front (QUNS_BUSY / RUNNING_D3D_FULL_SCREEN / PRESENTATION_MODE).</summary>
    private static bool IsFullscreenBusy()
    {
        try
        {
            return SHQueryUserNotificationState(out var state) == 0 &&
                   state is 2 or 3 or 4;
        }
        catch
        {
            return false;
        }
    }

    private void TouchLastSeen(bool save = false)
    {
        _settings.Current.LastSeenUtc = DateTimeOffset.UtcNow;
        if (save) _settings.Save();
    }
}
