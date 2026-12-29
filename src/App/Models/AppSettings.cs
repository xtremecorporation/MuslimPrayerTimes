using System.Text.Json.Serialization;

namespace PrayerTimes.App.Models;

/// <summary>One chosen sound for one alert of one prayer.</summary>
public sealed class SoundChoice
{
    public SoundSource Source { get; set; } = SoundSource.Bundled;

    /// <summary>Bundled id ("builtin-adhan-placeholder") or catalog id ("adhan-makkah").</summary>
    public string? Id { get; set; }

    /// <summary>Display name captured when chosen (catalog names are localized there).</summary>
    public string? DisplayName { get; set; }

    /// <summary>Absolute path when <see cref="Source"/> is CustomFile.</summary>
    public string? CustomFilePath { get; set; }

    public SoundChoice Clone() => new()
    {
        Source = Source, Id = Id, DisplayName = DisplayName, CustomFilePath = CustomFilePath,
    };

    public static SoundChoice Bundled(string id, string name) =>
        new() { Source = SoundSource.Bundled, Id = id, DisplayName = name };

    public static SoundChoice Silent() => new() { Source = SoundSource.Silent, DisplayName = "Silent" };
}

/// <summary>
/// Per-prayer notification matrix + inherit-based overrides (docs/parity.md 3.4).
/// Matrix toggles: Notify (toast at prayer time), Adhan (full adhan audio),
/// Remind (early reminder). Sound / reminder lead / iqamah offset are overrides:
/// null means "inherit the Defaults section value".
/// Sunrise never gets adhan or iqamah.
/// </summary>
public sealed class PrayerAlertSettings
{
    public bool Notify { get; set; } = true;
    public bool Adhan { get; set; }
    public bool Remind { get; set; }

    /// <summary>Sound override; null = inherit default sound / adhan.</summary>
    public SoundChoice? SoundOverride { get; set; }
    /// <summary>Reminder lead override (0–45); null = inherit default.</summary>
    public int? ReminderMinutesOverride { get; set; }
    /// <summary>Iqamah offset override (0–45, 0 = off); null = inherit default.</summary>
    public int? IqamahMinutesOverride { get; set; }

    /// <summary>0.0–1.0, per prayer (plan extra).</summary>
    public double Volume { get; set; } = 0.9;
    /// <summary>Seconds over which the sound fades in (0 = instant; plan extra).</summary>
    public int FadeInSeconds { get; set; }

    public int EffectiveReminderMinutes(AppSettings settings) =>
        Math.Clamp(ReminderMinutesOverride ?? settings.DefaultReminderMinutes, 0, 45);

    public int EffectiveIqamahMinutes(AppSettings settings) =>
        Math.Clamp(IqamahMinutesOverride ?? settings.DefaultIqamahMinutes, 0, 45);

    /// <summary>
    /// The sound that actually plays at prayer time: override first; otherwise the
    /// adhan (category default / chosen adhan) when Adhan or the global full-adhan
    /// default is on; otherwise the Defaults-section sound.
    /// </summary>
    public SoundChoice EffectivePrayerSound(AppSettings settings, PrayerName prayer)
    {
        if (SoundOverride is not null) return SoundOverride;
        if (Adhan || settings.DefaultPlayFullAdhan)
            return prayer == PrayerName.Fajr
                ? SoundChoice.Bundled("adhan-fajr-malmo", "Fajr Adhan (Malmö)")
                : SoundChoice.Bundled("adhan-makkah", "Makkah");
        return settings.DefaultSound;
    }
}

/// <summary>
/// Everything the app persists. Stored as JSON in %LocalAppData%\PrayerTimes\settings.json
/// with a settings.json.bak backup copy (see SettingsService).
/// Defaults are the Bangladesh defaults from the plan: Karachi method, Hanafi Asr.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Schema version for future migrations.</summary>
    public int SchemaVersion { get; set; } = 3;

    /// <summary>False until the first-run setup wizard finishes.</summary>
    public bool SetupCompleted { get; set; }

    // ---- General ----
    public string LanguageCode { get; set; } = "en";
    public AppTheme Theme { get; set; } = AppTheme.System;
    public bool AutoStart { get; set; } = true;
    public TrayLabelStyle LabelStyle { get; set; } = TrayLabelStyle.IconNameAndCountdown;
    public CountdownMode CountdownMode { get; set; } = CountdownMode.NextPrayer;
    public bool ShowIshraq { get; set; }
    public bool ShowHijriDate { get; set; } = true;
    /// <summary>Hijri day adjustment, -2..+2 (parity).</summary>
    public int HijriAdjustmentDays { get; set; }
    public bool Use24HourTime { get; set; }
    public bool ShowSecondsInCountdown { get; set; } = true;
    public bool AutoCheckForUpdates { get; set; } = true;

    // ---- Location ----
    public string? CountryCode { get; set; }          // ISO 3166-1 alpha-2, e.g. "BD"
    public string? CountryName { get; set; }
    public string? CityName { get; set; }
    public double Latitude { get; set; } = 23.8103;    // Dhaka until setup runs
    public double Longitude { get; set; } = 90.4125;
    public string TimeZoneId { get; set; } = "Bangladesh Standard Time";
    public bool UseAutoLocation { get; set; }
    public LocationMode LocationMode { get; set; } = LocationMode.Automatic;
    public double ElevationMeters { get; set; }
    public TimeZoneMode TimeZoneMode { get; set; } = TimeZoneMode.FollowSystem;
    /// <summary>Auto-pick calculation method from country; turning method by hand
    /// switches this off (parity), it can be re-enabled in Calculation.</summary>
    public bool AutoDetectMethod { get; set; }

    // ---- Calculation ----
    public string CalculationMethodId { get; set; } = "Karachi";
    public Madhab Madhab { get; set; } = Madhab.Hanafi;
    public HighLatitudeRule HighLatitudeRule { get; set; } = HighLatitudeRule.Automatic;
    public TimeSource TimeSource { get; set; } = TimeSource.Calculated;
    /// <summary>Manual (fixed) jamaat times "HH:mm" per prayer (parity defaults).</summary>
    public Dictionary<string, string> ManualFixedTimes { get; set; } = new()
    {
        ["Fajr"] = "05:00", ["Dhuhr"] = "13:30", ["Asr"] = "17:00",
        ["Maghrib"] = "18:30", ["Isha"] = "20:00",
    };
    /// <summary>Manual mode: adhan/reminder this many minutes before jamaat (0–60).</summary>
    public int AdhanBeforeJamaatMinutes { get; set; } = 15;
    /// <summary>Manual mode: keep Sunrise/waqt boundaries astronomical.</summary>
    public bool FollowWaqtForSunrise { get; set; } = true;
    /// <summary>Manual method editor extras (parity), applied in the
    /// calculation via PrayerCoreAdapter: horizon angle moves
    /// Sunrise/Maghrib, shadow factor (1 or 2) decides Asr.</summary>
    public double ManualHorizonAngle { get; set; } = 0.833;
    public int ManualAsrShadowFactor { get; set; } = 2;
    /// <summary>Manual method only.</summary>
    public double ManualFajrAngle { get; set; } = 18.0;
    public double ManualIshaAngle { get; set; } = 18.0;
    /// <summary>Manual method only: if &gt; 0, Isha = Maghrib + this many minutes instead of angle.</summary>
    public int ManualIshaIntervalMinutes { get; set; }
    /// <summary>Per-prayer manual minute adjustment (match the local mosque).</summary>
    public Dictionary<string, int> Adjustments { get; set; } = new();
    /// <summary>
    /// Precaution minutes: added to prayer start times so a prayer is never announced early
    /// (Sunrise is moved earlier by the same amount). Applied inside PrayerCore options.
    /// </summary>
    public int PrecautionMinutes { get; set; }

    // ---- Notifications & sound ----
    /// <summary>Master switch (parity): off = no scheduled alerts at all.</summary>
    public bool NotificationsEnabled { get; set; } = true;
    public bool ToastNotificationsEnabled { get; set; } = true;
    // Defaults section (parity 3.4): applies unless a prayer overrides it.
    public SoundChoice DefaultSound { get; set; } =
        SoundChoice.Bundled("builtin-notification-chime", "Gentle Chime");
    /// <summary>
    /// Full adhan at prayer time, ON by default. (Mac parity default was off with a
    /// short chime, but a prayer-times app whose adhan never plays by default fails
    /// its purpose — Rayhan's PC test, 2026-12-29. Still one toggle to turn off.)
    /// </summary>
    public bool DefaultPlayFullAdhan { get; set; } = true;
    /// <summary>Default early reminder lead, 0 = off (range 0–45).</summary>
    public int DefaultReminderMinutes { get; set; }
    /// <summary>Default iqamah offset, 0 = off (range 0–45).</summary>
    public int DefaultIqamahMinutes { get; set; }
    // Focus Mode (parity 3.5)
    public bool FocusEnabled { get; set; }
    public int FocusDurationMinutes { get; set; } = 15;
    public FocusBlur FocusBlur { get; set; } = FocusBlur.Medium;
    public FocusTrigger FocusTrigger { get; set; } = FocusTrigger.Obligatory;
    public bool FocusEmergencyExit { get; set; } = true;
    /// <summary>Show a "missed prayer" toast after wake-up / late start.</summary>
    public bool NotifyMissedPrayers { get; set; } = true;
    public Dictionary<string, PrayerAlertSettings> Prayers { get; set; } = CreateDefaultPrayers();

    /// <summary>Last moment the scheduler was alive (UTC) — drives missed-prayer notices.</summary>
    public DateTimeOffset? LastSeenUtc { get; set; }

    /// <summary>Last update check (UTC), shown in About.</summary>
    public DateTimeOffset? LastUpdateCheckUtc { get; set; }

    /// <summary>Announcement banners the user closed — never shown again.</summary>
    public List<string> DismissedAnnouncementIds { get; set; } = new();

    /// <summary>Notification announcements already shown — shown only once.</summary>
    public List<string> ShownNotificationIds { get; set; } = new();

    /// <summary>Anonymous usage numbers to the control panel (opt-out in Settings).</summary>
    public bool TelemetryEnabled { get; set; } = true;

    /// <summary>Random anonymous install id for counting installs (no personal data).</summary>
    public string? InstallId { get; set; }

    /// <summary>Background-cache small Muslim Player items for instant play.</summary>
    public bool BackgroundCacheEnabled { get; set; } = true;

    /// <summary>Prayer tracker: "yyyy-MM-dd" -> prayers marked done that day.</summary>
    public Dictionary<string, List<string>> PrayerLog { get; set; } = new();

    /// <summary>Fasting tracker: "yyyy-MM-dd" days marked as fasted.</summary>
    public List<string> FastingLog { get; set; } = new();

    /// <summary>Quiet adhan (notification only) while a fullscreen app /
    /// presentation / game is in front — meeting-friendly.</summary>
    public bool QuietAdhanWhenFullscreen { get; set; }

    /// <summary>Always-on-top desktop mini widget with next prayer.</summary>
    public bool DesktopWidgetEnabled { get; set; }

    [JsonIgnore]
    public string LocationDisplay =>
        string.IsNullOrWhiteSpace(CityName)
            ? (CountryName ?? "")
            : (string.IsNullOrWhiteSpace(CountryName) ? CityName! : $"{CityName}, {CountryName}");

    public PrayerAlertSettings For(PrayerName prayer)
    {
        var key = prayer.ToString();
        if (!Prayers.TryGetValue(key, out var value))
        {
            value = DefaultFor(prayer);
            Prayers[key] = value;
        }
        return value;
    }

    public int AdjustmentFor(PrayerName prayer) =>
        Adjustments.TryGetValue(prayer.ToString(), out var minutes) ? minutes : 0;

    public void SetAdjustment(PrayerName prayer, int minutes) =>
        Adjustments[prayer.ToString()] = Math.Clamp(minutes, -60, 60);

    private static Dictionary<string, PrayerAlertSettings> CreateDefaultPrayers() =>
        Enum.GetValues<PrayerName>().ToDictionary(p => p.ToString(), DefaultFor);

    private static PrayerAlertSettings DefaultFor(PrayerName prayer)
    {
        // Defaults: Notify and full Adhan on for every prayer (Sunrise has
        // no adhan), Remind on for Dhuhr (20m) and Maghrib (10m) only.
        var settings = new PrayerAlertSettings
        {
            Notify = prayer != PrayerName.Sunrise,
            Adhan = prayer != PrayerName.Sunrise,
            Remind = prayer is PrayerName.Dhuhr or PrayerName.Maghrib,
            ReminderMinutesOverride = prayer switch
            {
                PrayerName.Dhuhr => 20,
                PrayerName.Maghrib => 10,
                _ => null,
            },
        };
        if (prayer == PrayerName.Fajr)
            settings.FadeInSeconds = 10;
        return settings;
    }

    /// <summary>Repairs anything a hand-edited / older settings file might be missing.</summary>
    public void Normalize()
    {
        // Schema 1 -> 2 migration (2026-12-29 PC test): settings saved by the
        // first build had full adhan off by default, so prayer time only chimed.
        // Turn it on once; the user can switch it off again in Notifications.
        // Bangladesh installs also get the +3 minute Dhuhr precaution the
        // Islamic Foundation / local mosque timetables use (solar noon itself
        // is exact, but the waqt is announced a few minutes after zawal).
        if (SchemaVersion < 2)
        {
            DefaultPlayFullAdhan = true;
            Adjustments ??= new Dictionary<string, int>();
            if (string.IsNullOrWhiteSpace(CountryCode) ||
                string.Equals(CountryCode, "BD", StringComparison.OrdinalIgnoreCase))
                Adjustments.TryAdd("Dhuhr", 3);
            SchemaVersion = 2;
        }
        // Schema 2 -> 3 migration (2026-12-29 screenshot check): the global
        // full-adhan default was on, but each prayer's own Adhan toggle still
        // showed Off. Turn every prayer's adhan on once (Sunrise excluded);
        // the user can switch any of them off again in Notifications.
        if (SchemaVersion < 3)
        {
            PrayerLog ??= new Dictionary<string, List<string>>();
        FastingLog ??= new List<string>();
        Prayers ??= CreateDefaultPrayers();
            foreach (var prayer in Enum.GetValues<PrayerName>())
                if (prayer != PrayerName.Sunrise)
                    For(prayer).Adhan = true;
            SchemaVersion = 3;
        }
        Prayers ??= CreateDefaultPrayers();
        Adjustments ??= new Dictionary<string, int>();
        DefaultSound ??= SoundChoice.Bundled("builtin-notification-chime", "Gentle Chime");
        ManualFixedTimes ??= new Dictionary<string, string>();
        foreach (var prayer in Enum.GetValues<PrayerName>())
        {
            var p = For(prayer);
            if (p.ReminderMinutesOverride is not null)
                p.ReminderMinutesOverride = Math.Clamp(p.ReminderMinutesOverride.Value, 0, 45);
            if (p.IqamahMinutesOverride is not null)
                p.IqamahMinutesOverride = Math.Clamp(p.IqamahMinutesOverride.Value, 0, 45);
            p.Volume = Math.Clamp(p.Volume, 0.0, 1.0);
            p.FadeInSeconds = Math.Clamp(p.FadeInSeconds, 0, 120);
        }
        DefaultReminderMinutes = Math.Clamp(DefaultReminderMinutes, 0, 45);
        DefaultIqamahMinutes = Math.Clamp(DefaultIqamahMinutes, 0, 45);
        HijriAdjustmentDays = Math.Clamp(HijriAdjustmentDays, -2, 2);
        AdhanBeforeJamaatMinutes = Math.Clamp(AdhanBeforeJamaatMinutes, 0, 60);
        FocusDurationMinutes = Math.Clamp(FocusDurationMinutes, 2, 45);
        Latitude = Math.Clamp(Latitude, -90, 90);
        Longitude = Math.Clamp(Longitude, -180, 180);
        PrecautionMinutes = Math.Clamp(PrecautionMinutes, 0, 30);
        if (string.IsNullOrWhiteSpace(LanguageCode)) LanguageCode = "en";
        if (string.IsNullOrWhiteSpace(TimeZoneId)) TimeZoneId = TimeZoneInfo.Local.Id;
        CalculationMethodId = CalculationMethods.ById(CalculationMethodId).Id;
    }
}
