using Microsoft.UI.Dispatching;

namespace PrayerTimes.App.Services;

/// <summary>
/// Simple service locator: App creates every service once at startup and windows/pages
/// reach them through here. (A full DI container would be over-engineering for a tray app.)
/// </summary>
public static class AppServices
{
    public static SettingsService Settings { get; private set; } = null!;
    public static LocalizationService Loc { get; private set; } = null!;
    public static DataLoader Data { get; private set; } = null!;
    public static PrayerScheduleService Schedule { get; private set; } = null!;
    public static SoundCatalogService Catalog { get; private set; } = null!;
    public static AudioService Audio { get; private set; } = null!;
    public static NotificationService Notifications { get; private set; } = null!;
    public static UpdateService Updates { get; private set; } = null!;
    public static TrayIconService Tray { get; private set; } = null!;
    public static SchedulerService Scheduler { get; private set; } = null!;
    public static MuslimPlayerService Player { get; private set; } = null!;
    public static TelemetryService Telemetry { get; private set; } = null!;
    public static PlayerCacheService PlayerCache { get; private set; } = null!;
    public static DispatcherQueue Dispatcher { get; private set; } = null!;

    /// <summary>Set by App: opens (or focuses) the main window, optionally on a
    /// section ("home" | "qibla" | "calendar" | "player" | a settings page id).</summary>
    public static Action<string?>? OpenMainWindow { get; set; }

    /// <summary>Set by App: opens the main window on a settings page.</summary>
    public static Action<string?>? OpenSettings { get; set; }

    /// <summary>Set by App: shows/hides the tray panel.</summary>
    public static Action? TogglePanel { get; set; }

    /// <summary>HWND of the settings/wizard window, for file pickers.</summary>
    public static IntPtr PickerWindowHandle { get; set; }

    /// <summary>Set by App: shows the Focus Mode overlay (prayer, minutes).</summary>
    public static Action<Models.PrayerName, double>? ShowFocus { get; set; }

    /// <summary>Set by App: exits the app cleanly (panel Quit).</summary>
    public static Action? QuitApp { get; set; }

    /// <summary>Set by App: re-opens the setup wizard (General: run setup again).</summary>
    public static Action? OpenSetup { get; set; }

    /// <summary>Set by App: applies theme + language to every open window.</summary>
    public static Action? RefreshWindows { get; set; }

    /// <summary>Set by App: shows/hides the desktop widget per settings.</summary>
    public static Action? RefreshDesktopWidget { get; set; }

    public static void Initialize(DispatcherQueue dispatcher)
    {
        Dispatcher = dispatcher;
        Settings = new SettingsService();
        Settings.Load();
        Loc = new LocalizationService(Settings);
        Loc.SetLanguage(Settings.Current.LanguageCode == "system"
            ? System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
            : Settings.Current.LanguageCode);
        Data = new DataLoader(Settings);
        Schedule = new PrayerScheduleService(Settings);
        Catalog = new SoundCatalogService(Settings);
        Catalog.LoadLocal();
        Audio = new AudioService();
        Notifications = new NotificationService();
        Updates = new UpdateService(Settings);
        Tray = new TrayIconService();
        Scheduler = new SchedulerService(
            Settings, Schedule, Catalog, Audio, Notifications, Loc, dispatcher);
        Player = new MuslimPlayerService(Settings);
        Telemetry = new TelemetryService(Settings);
        PlayerCache = new PlayerCacheService(Settings);
        // The adhan always wins: pause Muslim Player playback when it starts.
        Audio.PlaybackStateChanged += (_, _) =>
        {
            if (Audio.IsPlaying) Player.Pause();
        };
    }
}
