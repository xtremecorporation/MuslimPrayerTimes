using System.Globalization;

namespace PrayerTimes.App.Helpers;

/// <summary>Time / countdown formatting shared by tray, panel, settings and toasts.</summary>
public static class TimeFormat
{
    /// <summary>"5:12 AM" or "17:12" depending on the user's 24-hour setting.</summary>
    public static string Format(DateTimeOffset time, bool use24Hour, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        return time.ToString(use24Hour ? "HH:mm" : "h:mm tt", culture);
    }

    /// <summary>Full countdown: "1:23:45" or "23:45" (hours omitted when zero).</summary>
    public static string Countdown(TimeSpan remaining, bool showSeconds = true)
    {
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        if (remaining.TotalHours >= 1)
            return showSeconds
                ? $"{(int)remaining.TotalHours}:{remaining.Minutes:00}:{remaining.Seconds:00}"
                : $"{(int)remaining.TotalHours}:{remaining.Minutes:00}";
        return showSeconds
            ? $"{remaining.Minutes}:{remaining.Seconds:00}"
            : $"{Math.Ceiling(remaining.TotalMinutes):0} min";
    }

    /// <summary>Short text drawn inside the tray icon: "42", "1h", "2h"…</summary>
    public static string IconCountdown(TimeSpan remaining)
    {
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        var minutes = (int)Math.Ceiling(remaining.TotalMinutes);
        if (minutes <= 99) return minutes.ToString(CultureInfo.InvariantCulture);
        var hours = (int)Math.Ceiling(remaining.TotalHours);
        return hours + "h";
    }

    /// <summary>Unit countdown as on macOS: "4h 21m" / "21m" (never a bare "1:24").</summary>
    public static string UnitsCountdown(TimeSpan remaining)
    {
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        var totalMinutes = (int)Math.Ceiling(remaining.TotalMinutes);
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;
        return hours > 0 ? $"{hours}h {minutes}m" : $"{minutes}m";
    }

    /// <summary>Human countdown for tooltips: "in 42 minutes", "in 1 hour 5 minutes".</summary>
    public static string HumanCountdown(TimeSpan remaining, Func<string, string> localize)
    {
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        var totalMinutes = (int)Math.Ceiling(remaining.TotalMinutes);
        if (totalMinutes < 60)
            return string.Format(localize("countdown.minutes"), totalMinutes);
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;
        return minutes == 0
            ? string.Format(localize("countdown.hours"), hours)
            : string.Format(localize("countdown.hoursMinutes"), hours, minutes);
    }
}
