using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;
using PrayerTimes.App.Views;

namespace PrayerTimes.App;

/// <summary>
/// Tray-first application: there is no main window. On launch the app lives in the
/// system tray; clicking the icon opens the panel, right-click opens the menu.
/// First run shows the setup wizard (country -> language -> city) instead.
/// </summary>
public partial class App : Application
{
    private PanelWindow? _panel;
    private MainWindow? _mainWindow;
    private DesktopWidgetWindow? _desktopWidget;
    private SetupWizardWindow? _wizard;
    private DispatcherQueueTimer? _catalogTimer;
    private DispatcherQueueTimer? _updateTimer;
    private readonly FocusOverlayManager _focus = new();
    private bool _exiting;

    public App()
    {
        // Handler FIRST: if InitializeComponent itself fails (missing PRI/resources
        // in the installed layout), the crash must still land in crash.log.
        UnhandledException += (_, e) =>
        {
            // A tray app must not die on a UI hiccup; log-and-continue beats a crash
            // that silently stops the adhan. (No telemetry — privacy promise.)
            e.Handled = true;
            CrashLog.Log("Application.UnhandledException", e.Exception);
        };
        InitializeComponent();
        CrashLog.Milestone("App InitializeComponent done");
    }

    /// <summary>Runs one startup phase; a failure is logged, never fatal to the rest.</summary>
    private static void Phase(string name, Action action)
    {
        try
        {
            action();
            CrashLog.Milestone($"OnLaunched phase ok: {name}");
        }
        catch (Exception ex)
        {
            CrashLog.Log($"OnLaunched phase failed: {name}", ex);
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        CrashLog.Milestone("OnLaunched start");
        var dispatcher = DispatcherQueue.GetForCurrentThread();

        // Services are the one fatal phase: without settings/schedule there is no app.
        try
        {
            AppServices.Initialize(dispatcher);
        }
        catch (Exception ex)
        {
            CrashLog.Log("AppServices.Initialize", ex);
            CrashLog.ShowFatalDialog("AppServices.Initialize", ex);
            Exit();
            return;
        }
        var settings = AppServices.Settings.Current;
        CrashLog.Milestone($"Services ready (setupCompleted={settings.SetupCompleted})");

        AppServices.OpenMainWindow = OpenMainWindow;
        AppServices.RefreshDesktopWidget = RefreshDesktopWidget;
        RegisterGlobalHotkey(dispatcher);
        AppServices.OpenSettings = page => OpenMainWindow(page ?? "general");
        AppServices.OpenSetup = () => ShowWizard();
        AppServices.QuitApp = ExitApp;
        AppServices.ShowFocus = (prayer, minutes) =>
            dispatcher.TryEnqueue(() => _focus.Show(prayer, minutes));
        AppServices.TogglePanel = TogglePanel;
        AppServices.RefreshWindows = RefreshWindows;

        // Every remaining phase is guarded: notifications/tray/scheduler/update
        // trouble must never stop the setup wizard (or panel) from appearing.
        Phase("notifications", () =>
        {
            AppServices.Notifications.Register();
            AppServices.Notifications.FallbackBalloon =
                (title, body) => AppServices.Tray.ShowBalloon(title, body);
            AppServices.Notifications.ActionInvoked += (_, action) =>
                dispatcher.TryEnqueue(() =>
                {
                    switch (action)
                    {
                        case "stop": AppServices.Audio.Stop(); break;
                        case "settings": OpenMainWindow("general"); break;
                        default: ShowPanel(); break;
                    }
                });
        });

        Phase("tray", () =>
        {
            AppServices.Tray.MenuProvider = BuildTrayMenu;
            AppServices.Tray.LeftClicked += (_, _) => dispatcher.TryEnqueue(TogglePanel);
            AppServices.Tray.DoubleClicked += (_, _) => dispatcher.TryEnqueue(() => OpenMainWindow(null));
            AppServices.Tray.MenuCommand += (_, command) =>
                dispatcher.TryEnqueue(() => OnTrayCommand(command));
            AppServices.Tray.Initialize();
        });

        Phase("scheduler", () =>
        {
            AppServices.Scheduler.Tick += (_, _) => RefreshTray();
            AppServices.Scheduler.Start();
            RefreshTray();
        });

        Phase("autostart", () =>
        {
            if (AutoStartService.IsEnabled() != settings.AutoStart)
                AutoStartService.SetEnabled(settings.AutoStart);
        });

        Phase("catalog", () =>
        {
            // Master notification targeting: catalog items of type
            // "notification" matching this country/city/language are shown
            // once as a Windows toast (docs/announcements.md).
            AppServices.Catalog.CatalogChanged += (_, _) =>
                dispatcher.TryEnqueue(ShowAnnouncementNotifications);
            AppServices.Catalog.CatalogChanged += (_, _) =>
                AppServices.PlayerCache.PrefetchInBackground(
                    AppServices.Catalog.PlayerCategories);
            AppServices.Telemetry.Start();
            _ = AppServices.Catalog.RefreshAsync();
            _catalogTimer = dispatcher.CreateTimer();
            // Announcements must feel real-time: re-check the catalog every
            // 15 minutes (a tiny JSON file; sounds/player ride along).
            _catalogTimer.Interval = string.IsNullOrWhiteSpace(AppInfo.PanelBaseUrl)
                ? TimeSpan.FromMinutes(15)
                : TimeSpan.FromSeconds(60); // direct sync with the panel
            _catalogTimer.Tick += (_, _) => _ = AppServices.Catalog.RefreshAsync();
            _catalogTimer.Start();
        });

        Phase("updates", () =>
        {
            AppServices.Updates.UpdateReadyToInstall += (_, _) =>
                dispatcher.TryEnqueue(() =>
                {
                    var version = AppServices.Updates.PendingVersion;
                    AppServices.Tray.ShowBalloon(
                        AppServices.Loc.Get("update.ready.title"),
                        AppServices.Loc.Format("update.ready.body", version ?? ""));
                    RefreshTray();
                });
            if (settings.AutoCheckForUpdates)
                _ = AppServices.Updates.CheckAndDownloadAsync(manual: false);
            _updateTimer = dispatcher.CreateTimer();
            _updateTimer.Interval = TimeSpan.FromHours(6);
            _updateTimer.Tick += (_, _) =>
            {
                if (AppServices.Settings.Current.AutoCheckForUpdates)
                    _ = AppServices.Updates.CheckAndDownloadAsync(manual: false);
            };
            _updateTimer.Start();
        });

        // A second launch (desktop shortcut etc.) pops the panel of this instance.
        SingleInstance.ListenForShowRequests(() => dispatcher.TryEnqueue(() => OpenMainWindow(null)));

        if (!settings.SetupCompleted)
        {
            try
            {
                ShowWizard();
                CrashLog.Milestone("Setup wizard shown");
            }
            catch (Exception ex)
            {
                CrashLog.Log("ShowWizard", ex);
                CrashLog.ShowFatalDialog("ShowWizard", ex);
            }
        }
        // Otherwise: tray only, no window — exactly like the macOS menu-bar app.

        CrashLog.Milestone("OnLaunched complete");
        RefreshDesktopWidget();

        if (CrashLog.SmokeTest)
        {
            // CI smoke test: startup finished; stay alive a few seconds (tray,
            // scheduler ticks, wizard render), then exit cleanly with code 0.
            var timer = dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(5);
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                // The adhan path must resolve to a real bundled file in the
                // installed layout (a missing audio file is silent failure).
                try
                {
                    var choice = Models.SoundChoice.Bundled("adhan-makkah", "Makkah");
                    var path = AppServices.Catalog.ResolvePlayablePath(
                        choice, Models.SoundCategories.Adhan);
                    var ok = path is not null && System.IO.File.Exists(path);
                    CrashLog.Milestone(ok
                        ? $"ADHAN OK {path}"
                        : $"ADHAN MISSING path={path ?? "(null)"}");
                }
                catch (Exception ex)
                {
                    CrashLog.Log("SmokeAdhanCheck", ex);
                    CrashLog.Milestone("ADHAN MISSING (exception)");
                }
                // Main window + sections must construct in the installed layout,
                // the Muslim Player catalog must load, Qibla must compute.
                try
                {
                    var main = new MainWindow();
                    foreach (var section in new[] { "home", "qibla", "calendar", "player", "tools", "general", "about" })
                        main.NavigateTo(section);
                    CrashLog.Milestone("MAIN OK");
                    // Tools labels must localize (the 1.0.13 screenshot bug:
                    // blank titles/buttons/inputs on the Tools page).
                    var tools = new Views.Pages.ToolsPage();
                    AppServices.Loc.Apply(tools);
                    var toolsOk = tools.SmokeLabelsPresent();
                    CrashLog.Milestone(toolsOk ? "TOOLS OK" : "TOOLS MISSING");
                    // Per-prayer adhan defaults ON (new install + migration).
                    var fresh = new Models.AppSettings();
                    fresh.Normalize();
                    var migrated = new Models.AppSettings { SchemaVersion = 2 };
                    foreach (var prayer in Enum.GetValues<Models.PrayerName>())
                        migrated.For(prayer).Adhan = false;
                    migrated.Normalize();
                    bool AllAdhanOn(Models.AppSettings st) =>
                        Enum.GetValues<Models.PrayerName>()
                            .Where(prayer => prayer != Models.PrayerName.Sunrise)
                            .All(prayer => st.For(prayer).Adhan);
                    CrashLog.Milestone(AllAdhanOn(fresh) && AllAdhanOn(migrated)
                        ? "ADHAN DEFAULT OK" : "ADHAN DEFAULT MISSING");
                    var categories = AppServices.Catalog.PlayerCategories;
                    var quran = categories.FirstOrDefault(c => c.Kind == "quran");
                    CrashLog.Milestone(quran is { Reciters.Count: > 0 } &&
                                       AppServices.Player.Surahs.Count == 114
                        ? $"PLAYER OK categories={categories.Count} reciters={quran.Reciters.Count}"
                        : "PLAYER MISSING");
                    var settings = AppServices.Settings.Current;
                    var bearing = PrayerCore.Qibla.BearingDegrees(
                        new PrayerCore.Coordinates(settings.Latitude, settings.Longitude));
                    CrashLog.Milestone(bearing is >= 0 and < 360
                        ? $"QIBLA OK {bearing:0.0}"
                        : "QIBLA MISSING");
                }
                catch (Exception ex)
                {
                    CrashLog.Log("SmokeMainWindow", ex);
                    CrashLog.Milestone("MAIN MISSING (exception)");
                }
                CrashLog.Milestone("SMOKE OK");
                ExitApp();
            };
            timer.Start();
        }
    }

    private void ShowAnnouncementNotifications()
    {
        try
        {
            var settings = AppServices.Settings.Current;
            if (!settings.SetupCompleted) return;
            var now = DateTimeOffset.Now;
            var changed = false;
            foreach (var item in AppServices.Catalog.Announcements)
            {
                if (!string.Equals(item.Type, "notification",
                        StringComparison.OrdinalIgnoreCase)) continue;
                if (!item.IsActiveAt(now)) continue;
                if (settings.ShownNotificationIds.Contains(item.Id)) continue;
                if (item.Countries.Count > 0 &&
                    (settings.CountryCode is null ||
                     !item.Countries.Contains(settings.CountryCode,
                         StringComparer.OrdinalIgnoreCase))) continue;
                if (item.Cities.Count > 0 &&
                    (settings.CityName is null ||
                     !item.Cities.Contains(settings.CityName,
                         StringComparer.OrdinalIgnoreCase))) continue;
                if (item.Languages.Count > 0 &&
                    !item.Languages.Contains(AppServices.Loc.CurrentCode,
                        StringComparer.OrdinalIgnoreCase)) continue;

                var lang = AppServices.Loc.CurrentCode;
                AppServices.Notifications.Show(
                    item.TitleFor(lang), item.BodyFor(lang),
                    "announcement-" + item.Id);
                settings.ShownNotificationIds.Add(item.Id);
                changed = true;
            }
            if (changed) AppServices.Settings.Save();
        }
        catch (Exception ex)
        {
            CrashLog.Log("AnnouncementNotifications", ex);
        }
    }

    // ------------------------------------------------------------------ tray

    private void RefreshTray()
    {
        try
        {
            var settings = AppServices.Settings.Current;
            var loc = AppServices.Loc;
            var (nextPrayer, nextAt, _) = AppServices.Schedule.NextPrayer();

            // Countdown mode (parity): next prayer, or current waqt remaining
            // (falls back to next-prayer between Sunrise and Dhuhr).
            var prayer = nextPrayer;
            var at = nextAt;
            var waqtMode = false;
            if (settings.CountdownMode == CountdownMode.CurrentWaqt &&
                AppServices.Schedule.CurrentWaqt() is { } waqt)
            {
                prayer = waqt.Prayer;
                at = waqt.EndsAt;
                waqtMode = true;
            }

            var remaining = at - DateTimeOffset.Now;
            var name = loc.PrayerName(prayer);
            var time = TimeFormat.Format(nextAt, settings.Use24HourTime, loc.Culture);
            var units = TimeFormat.UnitsCountdown(remaining);
            // Exact macOS label wording: "Asr in 4h 21m" / "Asr 40m left".
            var countdownLabel = waqtMode
                ? loc.Format("tray.waqtLeft", name, units)
                : loc.Format("tray.nameIn", name, units);
            var minutes = TimeFormat.IconCountdown(remaining);
            var hour = nextAt.ToString(settings.Use24HourTime ? "HH" : "h");

            var (iconText, tooltip) = settings.LabelStyle switch
            {
                TrayLabelStyle.IconOnly => ((string?)null, countdownLabel),
                TrayLabelStyle.CountdownOnly => (minutes,
                    waqtMode ? loc.Format("tray.left", units) : loc.Format("tray.in", units)),
                TrayLabelStyle.IconAndCountdown => (minutes, countdownLabel),
                TrayLabelStyle.NameAndCountdown => (minutes, countdownLabel),
                TrayLabelStyle.NameAndClock => (hour, $"{name} {time}"),
                TrayLabelStyle.IconNameAndClock => (hour, $"{name} {time}"),
                _ => (minutes, countdownLabel), // IconNameAndCountdown (default)
            };

            if (AppServices.Updates.HasPendingUpdate)
                tooltip += "\n" + loc.Get("update.ready.title");

            AppServices.Tray.Update(iconText, tooltip);
        }
        catch
        {
            // Calculation edge case: keep the previous icon rather than crashing.
        }
    }

    private static string Initial(string name) =>
        string.IsNullOrEmpty(name) ? "•" : name[..1].ToUpperInvariant();

    private IReadOnlyList<(TrayMenuCommand, string, bool, bool)> BuildTrayMenu()
    {
        var loc = AppServices.Loc;
        var items = new List<(TrayMenuCommand, string, bool, bool)>
        {
            (TrayMenuCommand.OpenPanel, loc.Get("menu.openPanel"), true, false),
            (TrayMenuCommand.OpenApp, loc.Get("menu.openApp"), true, false),
            (TrayMenuCommand.OpenSettings, loc.Get("menu.settings"), true, false),
        };
        if (AppServices.Audio.IsPlaying)
            items.Add((TrayMenuCommand.StopAdhan, loc.Get("menu.stopAdhan"), true, true));
        if (AppServices.Updates.HasPendingUpdate)
            items.Add((TrayMenuCommand.RestartToUpdate,
                loc.Format("menu.restartToUpdate", AppServices.Updates.PendingVersion ?? ""), true, true));
        else
            items.Add((TrayMenuCommand.CheckForUpdates, loc.Get("menu.checkUpdates"), true, true));
        items.Add((TrayMenuCommand.Exit, loc.Get("menu.exit"), true, true));
        return items;
    }

    private void OnTrayCommand(TrayMenuCommand command)
    {
        switch (command)
        {
            case TrayMenuCommand.OpenPanel: ShowPanel(); break;
            case TrayMenuCommand.OpenApp: OpenMainWindow(null); break;
            case TrayMenuCommand.OpenSettings: OpenMainWindow("general"); break;
            case TrayMenuCommand.StopAdhan: AppServices.Audio.Stop(); break;
            case TrayMenuCommand.CheckForUpdates:
                _ = CheckForUpdatesFromTrayAsync();
                break;
            case TrayMenuCommand.RestartToUpdate:
                AppServices.Updates.RestartToUpdate();
                break;
            case TrayMenuCommand.Exit:
                ExitApp();
                break;
        }
    }

    private async Task CheckForUpdatesFromTrayAsync()
    {
        var loc = AppServices.Loc;
        var status = await AppServices.Updates.CheckAndDownloadAsync(manual: true);
        var message = status switch
        {
            "upToDate" => loc.Get("update.upToDate"),
            "downloaded" => loc.Format("update.ready.body", AppServices.Updates.PendingVersion ?? ""),
            "notInstalled" => loc.Get("update.notInstalled"),
            "busy" => loc.Get("update.checking"),
            _ => loc.Get("update.failed"),
        };
        AppServices.Tray.ShowBalloon(AppInfo.AppName, message);
    }

    // ------------------------------------------------------------------ windows

    private void TogglePanel()
    {
        if (_panel is { Visible: true })
            _panel.HidePanel();
        else
            ShowPanel();
    }

    private void ShowPanel()
    {
        if (!AppServices.Settings.Current.SetupCompleted)
        {
            ShowWizard();
            return;
        }
        _panel ??= new PanelWindow();
        ApplyThemeAndLanguage(_panel);
        _panel.ShowPanel();
    }

    /// <summary>Double-click / second launch / tray "Open": the full main window.</summary>
    private void OpenMainWindow(string? section)
    {
        if (!AppServices.Settings.Current.SetupCompleted)
        {
            ShowWizard();
            return;
        }
        if (_mainWindow is null)
        {
            _mainWindow = new MainWindow();
            _mainWindow.Closed += (_, _) => _mainWindow = null;
        }
        ApplyThemeAndLanguage(_mainWindow);
        _mainWindow.Activate();
        _mainWindow.NavigateTo(section);
    }

    private void RefreshDesktopWidget()
    {
        if (AppServices.Settings.Current.DesktopWidgetEnabled &&
            AppServices.Settings.Current.SetupCompleted)
        {
            _desktopWidget ??= new DesktopWidgetWindow();
            _desktopWidget.Activate();
        }
        else if (_desktopWidget is not null)
        {
            _desktopWidget.Close();
            _desktopWidget = null;
        }
    }

    // Ctrl+Alt+P opens the main window from anywhere (PrayerBar-style).
    // Message-only window + RegisterHotKey; failure is harmless.
    private IntPtr _hotkeyWindow;
    private WndProcDelegate? _hotkeyProc;

    private delegate IntPtr WndProcDelegate(
        IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet =
        System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr CreateWindowExW(int exStyle, string className,
        string windowName, int style, int x, int y, int width, int height,
        IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet =
        System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr SetWindowLongPtrW(IntPtr hwnd, int index, IntPtr value);

    private void RegisterGlobalHotkey(Microsoft.UI.Dispatching.DispatcherQueue dispatcher)
    {
        try
        {
            _hotkeyWindow = CreateWindowExW(0, "Static", "MuslimPrayerTimesHotkey",
                0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (_hotkeyWindow == IntPtr.Zero) return;
            _hotkeyProc = (hwnd, msg, wParam, lParam) =>
            {
                if (msg == 0x0312) // WM_HOTKEY
                    dispatcher.TryEnqueue(() => OpenMainWindow(null));
                return DefWindowProcW(hwnd, msg, wParam, lParam);
            };
            SetWindowLongPtrW(_hotkeyWindow, -4,
                System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(_hotkeyProc));
            RegisterHotKey(_hotkeyWindow, 1, 0x0002 | 0x0001, 0x50); // Ctrl+Alt+P
        }
        catch
        {
            // Shortcut is a convenience; never block startup on it.
        }
    }

    private void ShowWizard()
    {
        if (_wizard is not null)
        {
            _wizard.Activate();
            return;
        }
        _wizard = new SetupWizardWindow();
        _wizard.Completed += (_, _) =>
        {
            _wizard = null;
            RefreshTray();
            ShowPanel();
        };
        _wizard.Closed += (_, _) => _wizard = null;
        ApplyThemeAndLanguage(_wizard);
        _wizard.Activate();
    }

    private void RefreshWindows()
    {
        if (_panel is not null) ApplyThemeAndLanguage(_panel);
        if (_mainWindow is not null) ApplyThemeAndLanguage(_mainWindow);
        if (_wizard is not null) ApplyThemeAndLanguage(_wizard);
        RefreshTray();
    }

    private static void ApplyThemeAndLanguage(Window window)
    {
        if (window.Content is FrameworkElement root)
        {
            root.RequestedTheme = AppServices.Settings.Current.Theme switch
            {
                AppTheme.Light => ElementTheme.Light,
                AppTheme.Dark => ElementTheme.Dark,
                _ => ElementTheme.Default,
            };
            AppServices.Loc.Apply(root);
        }
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        AppServices.Audio.Stop();
        _focus.Dispose();
        AppServices.Scheduler.Stop();
        // "Later" updates apply now that we are exiting (Velopack).
        AppServices.Updates.ApplyOnExit();
        AppServices.Tray.Dispose();
        AppServices.Notifications.Unregister();
        Exit();
    }
}
