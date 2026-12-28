namespace PrayerTimes.App.Models;

/// <summary>The six daily times shown in the panel (Sunrise included, as on macOS).</summary>
public enum PrayerName
{
    Fajr = 0,
    Sunrise = 1,
    Dhuhr = 2,
    Asr = 3,
    Maghrib = 4,
    Isha = 5,
}

/// <summary>The three alert kinds every prayer can have (macOS parity).</summary>
public enum AlertKind
{
    /// <summary>At the prayer time itself (full adhan by default).</summary>
    PrayerTime = 0,
    /// <summary>N minutes before the prayer time.</summary>
    Reminder = 1,
    /// <summary>N minutes after the prayer time (iqamah).</summary>
    Iqamah = 2,
}

/// <summary>
/// The seven tray label styles — Windows rendering of the macOS menu-bar label styles
/// (docs/parity.md section 8). Windows cannot put a long text label next to the tray
/// icon, so each style is expressed through (a) what is drawn inside the icon and
/// (b) the tooltip text, which carries the exact macOS label wording.
/// </summary>
public enum TrayLabelStyle
{
    /// <summary>1. Icon only (app logo). Tooltip: next prayer + countdown.</summary>
    IconOnly = 0,
    /// <summary>2. Countdown only ("in 21m"). Icon: minutes; tooltip: countdown.</summary>
    CountdownOnly = 1,
    /// <summary>3. Icon + countdown. Icon: minutes on brand background.</summary>
    IconAndCountdown = 2,
    /// <summary>4. Name + countdown ("Asr in 4h 21m") in the tooltip.</summary>
    NameAndCountdown = 3,
    /// <summary>5. Icon + name + countdown (macOS default).</summary>
    IconNameAndCountdown = 4,
    /// <summary>6. Name + clock ("Asr 16:42") in the tooltip; icon: hour.</summary>
    NameAndClock = 5,
    /// <summary>7. Icon + name + clock.</summary>
    IconNameAndClock = 6,
}

/// <summary>What the countdown counts down to (parity: separate from label style).</summary>
public enum CountdownMode
{
    /// <summary>Time until the next prayer starts ("Asr in 40m"). Default.</summary>
    NextPrayer = 0,
    /// <summary>Time left in the current waqt ("Asr 40m left"); falls back to
    /// next-prayer countdown between Sunrise and Dhuhr.</summary>
    CurrentWaqt = 1,
}

public enum LocationMode { Automatic = 0, Manual = 1 }
public enum TimeZoneMode { FollowSystem = 0, Explicit = 1 }
public enum TimeSource { Calculated = 0, ManualFixed = 1 }

public enum FocusBlur { Low = 0, Medium = 1, High = 2, Opaque = 3 }
public enum FocusTrigger { Obligatory = 0, AllPrayerTimes = 1, FajrAndIshaOnly = 2 }

public enum AppTheme
{
    System = 0,
    Light = 1,
    Dark = 2,
}

/// <summary>Asr calculation school.</summary>
public enum Madhab
{
    /// <summary>Asr shadow factor 2 (Bangladesh default).</summary>
    Hanafi = 0,
    /// <summary>Asr shadow factor 1 (Shafi'i / Maliki / Hanbali).</summary>
    Standard = 1,
}

/// <summary>Rule used when the sun never reaches the Fajr/Isha angle (high latitudes).</summary>
public enum HighLatitudeRule
{
    /// <summary>Method's recommended rule (parity default); maps to AngleBased,
    /// except Moonsighting which carries its own seasonal rule in PrayerCore.</summary>
    Automatic = 4,
    None = 0,
    MiddleOfNight = 1,
    OneSeventh = 2,
    AngleBased = 3,
}

/// <summary>
/// Calculation methods — the ten from the macOS app. Ids are stable strings in settings
/// and in countries.json ("method"), so they must never be renamed once released.
/// </summary>
public static class CalculationMethods
{
    public sealed record MethodInfo(string Id, string DisplayName, string Detail);

    // Ids match countries.json "method" values exactly (coordinator data).
    public static readonly IReadOnlyList<MethodInfo> All = new[]
    {
        new MethodInfo("Karachi",          "University of Islamic Sciences, Karachi", "Fajr 18°, Isha 18°"),
        new MethodInfo("MuslimWorldLeague","Muslim World League",                     "Fajr 18°, Isha 17°"),
        new MethodInfo("ISNA",             "ISNA (North America)",                    "Fajr 15°, Isha 15°"),
        new MethodInfo("UmmAlQura",        "Umm al-Qura, Makkah",                     "Fajr 18.5°, Isha 90 min after Maghrib"),
        new MethodInfo("Egyptian",         "Egyptian General Authority",              "Fajr 19.5°, Isha 17.5°"),
        new MethodInfo("Diyanet",          "Diyanet, Türkiye",                        "Fajr 18°, Isha 17°"),
        new MethodInfo("Moonsighting",     "Moonsighting Committee",                  "Fajr 18°, Isha 18° (seasonal)"),
        new MethodInfo("JAKIM",            "JAKIM, Malaysia",                         "Fajr 20°, Isha 18°"),
        new MethodInfo("Kemenag",          "Kemenag, Indonesia",                      "Fajr 20°, Isha 18°"),
        new MethodInfo("Manual",           "Manual angles",                           "Your own Fajr / Isha angles"),
    };

    public static MethodInfo ById(string? id) =>
        All.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase))
        ?? All[0]; // Karachi — Bangladesh default
}

/// <summary>Where a chosen sound comes from.</summary>
public enum SoundSource
{
    /// <summary>Shipped inside the app (Makkah/Madinah adhan, default chime) — works offline.</summary>
    Bundled = 0,
    /// <summary>Downloaded from the remote sound catalog into the user data folder.</summary>
    Catalog = 1,
    /// <summary>A file the user picked from their own PC.</summary>
    CustomFile = 2,
    /// <summary>No sound at all (toast only).</summary>
    Silent = 3,
}

/// <summary>Sound categories in the remote catalog (catalog/catalog.json "category").</summary>
public static class SoundCategories
{
    public const string Adhan = "adhan";
    public const string FajrAdhan = "fajr-adhan";
    public const string Reminder = "reminder";
    public const string Iqamah = "iqamah";
    public const string Notification = "notification";

    public static string For(PrayerName prayer, AlertKind kind) => kind switch
    {
        AlertKind.PrayerTime => prayer == PrayerName.Fajr ? FajrAdhan : Adhan,
        AlertKind.Reminder => Reminder,
        AlertKind.Iqamah => Iqamah,
        _ => Notification,
    };
}
