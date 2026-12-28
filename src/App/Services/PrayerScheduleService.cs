using PrayerTimes.App.Models;

namespace PrayerTimes.App.Services;

/// <summary>One scheduled alert instant derived from the prayer times + settings.</summary>
public sealed record AlertEvent(PrayerName Prayer, AlertKind Kind, DateTimeOffset FireAt, DateTimeOffset PrayerAt);

/// <summary>
/// Turns settings + PrayerCore results into "today / tomorrow / next prayer / alerts".
/// All times are in the location's timezone (which may differ from the PC's timezone
/// when the user picks a far-away city); countdowns compare absolute instants.
/// </summary>
public sealed class PrayerScheduleService
{
    private readonly SettingsService _settings;
    private readonly Dictionary<DateOnly, PrayerDay> _cache = new();
    private string _cacheKey = "";

    public PrayerScheduleService(SettingsService settings)
    {
        _settings = settings;
        _settings.SettingsChanged += (_, _) => Invalidate();
    }

    /// <summary>The location's timezone (falls back to the PC timezone if unknown).</summary>
    public TimeZoneInfo TimeZone => ResolveTimeZone(_settings.Current.TimeZoneId);

    /// <summary>"Now" as seen at the location.</summary>
    public DateTimeOffset NowAtLocation => TimeZoneInfo.ConvertTime(DateTimeOffset.Now, TimeZone);

    public void Invalidate()
    {
        _cache.Clear();
        _cacheKey = "";
    }

    public PrayerDay GetDay(DateOnly date)
    {
        var s = _settings.Current;
        // Any calculation-relevant change invalidates cached days.
        var key = string.Join('|',
            s.Latitude, s.Longitude, s.TimeZoneId, s.CalculationMethodId, s.Madhab,
            s.HighLatitudeRule, s.ManualFajrAngle, s.ManualIshaAngle,
            s.ManualIshaIntervalMinutes, s.PrecautionMinutes,
            string.Join(',', s.Adjustments.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{kv.Value}")),
            s.TimeSource, s.FollowWaqtForSunrise,
            string.Join(',', s.ManualFixedTimes.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{kv.Value}")));
        if (key != _cacheKey)
        {
            _cache.Clear();
            _cacheKey = key;
        }

        if (!_cache.TryGetValue(date, out var day))
        {
            day = s.TimeSource == TimeSource.ManualFixed
                ? ManualFixedDay(s, date)
                : PrayerCoreAdapter.CalculateDay(s, date, TimeZone);
            _cache[date] = day;
            // Keep the cache tiny: yesterday..tomorrow is all the app ever needs.
            foreach (var old in _cache.Keys.Where(d => Math.Abs(d.DayNumber - date.DayNumber) > 2).ToList())
                _cache.Remove(old);
        }
        return day;
    }

    public PrayerDay Today => GetDay(DateOnly.FromDateTime(NowAtLocation.DateTime));
    public PrayerDay Tomorrow => GetDay(DateOnly.FromDateTime(NowAtLocation.DateTime).AddDays(1));

    /// <summary>
    /// The next prayer (name, instant, and whether it falls tomorrow). After Isha this is
    /// tomorrow's Fajr. Sunrise counts as a "next" entry for display, matching the panel.
    /// </summary>
    public (PrayerName Prayer, DateTimeOffset At, bool IsTomorrow) NextPrayer(DateTimeOffset? now = null)
    {
        var instant = now ?? DateTimeOffset.Now;
        foreach (var prayer in Enum.GetValues<PrayerName>())
        {
            if (Today.Times.TryGetValue(prayer, out var at) && at > instant)
                return (prayer, at, false);
        }
        var fajr = Tomorrow.Times.TryGetValue(PrayerName.Fajr, out var f) ? f : instant.AddHours(6);
        return (PrayerName.Fajr, fajr, true);
    }

    /// <summary>The most recent prayer that has already started today, if any.</summary>
    public (PrayerName Prayer, DateTimeOffset At)? PreviousPrayer(DateTimeOffset? now = null)
    {
        var instant = now ?? DateTimeOffset.Now;
        (PrayerName, DateTimeOffset)? previous = null;
        foreach (var prayer in Enum.GetValues<PrayerName>())
        {
            if (Today.Times.TryGetValue(prayer, out var at) && at <= instant)
                previous = (prayer, at);
        }
        return previous;
    }

    /// <summary>Ishraq: shortly after Sunrise (panel row, never highlighted).</summary>
    public const int IshraqMinutesAfterSunrise = 15;

    public DateTimeOffset? IshraqTime =>
        Today.Times.TryGetValue(PrayerName.Sunrise, out var sunrise)
            ? sunrise.AddMinutes(IshraqMinutesAfterSunrise)
            : null;

    /// <summary>
    /// Current waqt for the countdown's CurrentWaqt mode: the prayer whose window
    /// is open now and when it ends. Null between Sunrise and Dhuhr (no obligatory
    /// waqt) and before Fajr — callers fall back to next-prayer countdown (parity).
    /// </summary>
    public (PrayerName Prayer, DateTimeOffset EndsAt)? CurrentWaqt(DateTimeOffset? now = null)
    {
        var instant = now ?? DateTimeOffset.Now;
        var today = Today;
        (PrayerName Prayer, PrayerName? EndsWith)[] windows =
        {
            (PrayerName.Fajr, PrayerName.Sunrise),
            (PrayerName.Dhuhr, PrayerName.Asr),
            (PrayerName.Asr, PrayerName.Maghrib),
            (PrayerName.Maghrib, PrayerName.Isha),
            (PrayerName.Isha, null), // ends at tomorrow's Fajr
        };
        foreach (var (prayer, endsWith) in windows)
        {
            if (!today.Times.TryGetValue(prayer, out var start) || instant < start) continue;
            var end = endsWith is not null && today.Times.TryGetValue(endsWith.Value, out var e)
                ? e
                : Tomorrow.Times.TryGetValue(PrayerName.Fajr, out var fajr) ? fajr : start.AddHours(6);
            if (instant < end) return (prayer, end);
        }
        return null;
    }

    /// <summary>
    /// Manual (fixed) jamaat times (parity): the five obligatory prayers at the
    /// user's fixed clock times in the location timezone; Sunrise stays
    /// astronomical when FollowWaqtForSunrise is on.
    /// </summary>
    private PrayerDay ManualFixedDay(AppSettings settings, DateOnly date)
    {
        var zone = TimeZone;
        var offset = zone.GetUtcOffset(date.ToDateTime(new TimeOnly(12, 0)));
        var times = new Dictionary<PrayerName, DateTimeOffset>();

        foreach (var prayer in Enum.GetValues<PrayerName>())
        {
            if (prayer == PrayerName.Sunrise) continue;
            var text = settings.ManualFixedTimes.TryGetValue(prayer.ToString(), out var value)
                ? value
                : "12:00";
            var clock = TimeOnly.TryParse(text, out var parsed) ? parsed : new TimeOnly(12, 0);
            times[prayer] = new DateTimeOffset(date.ToDateTime(clock), offset)
                .AddMinutes(settings.AdjustmentFor(prayer));
        }

        // Sunrise: astronomical (calculated) so the Fajr window boundary stays true.
        try
        {
            var calculated = PrayerCoreAdapter.CalculateDay(settings, date, zone);
            times[PrayerName.Sunrise] = calculated[PrayerName.Sunrise];
        }
        catch
        {
            times[PrayerName.Sunrise] = times[PrayerName.Fajr].AddHours(1);
        }
        return new PrayerDay(date, times);
    }

    /// <summary>
    /// All enabled alerts for yesterday/today/tomorrow (yesterday covers an Isha iqamah
    /// that lands after midnight; tomorrow covers a Fajr reminder before midnight).
    /// </summary>
    public IReadOnlyList<AlertEvent> UpcomingAlerts(DateTimeOffset from, DateTimeOffset to)
    {
        var events = new List<AlertEvent>();
        var today = DateOnly.FromDateTime(NowAtLocation.DateTime);
        foreach (var date in new[] { today.AddDays(-1), today, today.AddDays(1) })
        {
            var day = GetDay(date);
            if (!_settings.Current.NotificationsEnabled) break;
            foreach (var prayer in Enum.GetValues<PrayerName>())
            {
                if (!day.Times.TryGetValue(prayer, out var prayerAt)) continue;
                var alert = _settings.Current.For(prayer);
                var isSunrise = prayer == PrayerName.Sunrise;

                // Prayer-time alert: Notify (toast) and/or Adhan (audio).
                // In manual-fixed mode it fires AdhanBeforeJamaatMinutes early.
                if (alert.Notify || (alert.Adhan && !isSunrise))
                {
                    var fireAt = _settings.Current.TimeSource == TimeSource.ManualFixed && !isSunrise
                        ? prayerAt.AddMinutes(-_settings.Current.AdhanBeforeJamaatMinutes)
                        : prayerAt;
                    events.Add(new AlertEvent(prayer, AlertKind.PrayerTime, fireAt, prayerAt));
                }
                if (alert.Remind)
                {
                    var lead = alert.EffectiveReminderMinutes(_settings.Current);
                    if (lead > 0)
                        events.Add(new AlertEvent(prayer, AlertKind.Reminder,
                            prayerAt.AddMinutes(-lead), prayerAt));
                }
                if (!isSunrise && alert.Notify)
                {
                    var iqamah = alert.EffectiveIqamahMinutes(_settings.Current);
                    if (iqamah > 0)
                        events.Add(new AlertEvent(prayer, AlertKind.Iqamah,
                            prayerAt.AddMinutes(iqamah), prayerAt));
                }
            }
        }
        return events
            .Where(e => e.FireAt >= from && e.FireAt <= to)
            .OrderBy(e => e.FireAt)
            .ToList();
    }

    /// <summary>
    /// Resolves a timezone id that may be IANA ("Asia/Dhaka", as stored in countries.json)
    /// or Windows ("Bangladesh Standard Time"). .NET on Windows accepts both in modern
    /// versions; the conversion helpers cover older data.
    /// </summary>
    public static TimeZoneInfo ResolveTimeZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Local;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch { /* fall through to conversion */ }

        try
        {
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var windowsId) && windowsId is not null)
                return TimeZoneInfo.FindSystemTimeZoneById(windowsId);
        }
        catch { /* ignored */ }

        try
        {
            if (TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out var ianaId) && ianaId is not null)
                return TimeZoneInfo.FindSystemTimeZoneById(ianaId);
        }
        catch { /* ignored */ }

        return TimeZoneInfo.Local;
    }
}
