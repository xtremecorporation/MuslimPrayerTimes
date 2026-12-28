using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PrayerTimes.App.Services;
using Velopack;

namespace PrayerTimes.App;

/// <summary>
/// Custom entry point (DISABLE_XAML_GENERATED_MAIN is set in the csproj).
/// Velopack MUST run first: when Windows launches the exe with Velopack's install/update/
/// uninstall hooks, VelopackApp.Run() handles them and exits before any UI starts.
/// Everything is wrapped so a startup crash lands in crash.log + a visible dialog
/// instead of a spinner that silently vanishes.
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        CrashLog.InstallGlobalHandlers();
        CrashLog.SmokeTest = args.Any(a =>
            string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase));
        CrashLog.Milestone(
            $"Main start (version {AppInfo.Version}, smoke={CrashLog.SmokeTest}, " +
            $"base={AppContext.BaseDirectory})");

        try
        {
            VelopackApp.Build()
                .OnFirstRun(_ => { /* first-run flag is handled via settings (SetupCompleted) */ })
                .Run();
            CrashLog.Milestone("Velopack hooks done");

            // Single instance: a second launch just asks the running copy to show its panel.
            // (Skipped for the CI smoke test, which must run even if a copy is alive.)
            if (!CrashLog.SmokeTest && !SingleInstance.TryAcquire())
            {
                CrashLog.Milestone("Another instance is running; signalled it and exiting");
                SingleInstance.SignalExistingInstance();
                return 0;
            }

            WinRT.ComWrappersSupport.InitializeComWrappers();
            CrashLog.Milestone("Starting WinUI Application");
            Application.Start(_ =>
            {
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                var app = new App();
            });
            CrashLog.Milestone("Application exited normally");
            return 0;
        }
        catch (Exception ex)
        {
            CrashLog.Log("Program.Main", ex);
            CrashLog.ShowFatalDialog("Program.Main", ex);
            return 1;
        }
    }
}

/// <summary>
/// Named-mutex single-instance guard + a named event the second process signals so the
/// running tray app pops its panel (e.g. when the user double-clicks the desktop shortcut).
/// </summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\PrayerTimes.App.SingleInstance";
    private const string ShowEventName = @"Local\PrayerTimes.App.ShowPanel";

    private static Mutex? _mutex;
    private static EventWaitHandle? _showEvent;

    public static bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: false, MutexName, out var createdNew);
        if (createdNew)
        {
            _mutex.WaitOne();
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            return true;
        }

        // The mutex already exists. If the previous owner crashed without releasing
        // it, the mutex is abandoned and WaitOne grants ownership (throwing
        // AbandonedMutexException) — that must count as "we are the instance",
        // otherwise every launch after a crash would silently exit forever.
        try
        {
            if (_mutex.WaitOne(0))
            {
                _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
                return true;
            }
        }
        catch (AbandonedMutexException)
        {
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            return true;
        }

        _mutex.Dispose();
        _mutex = null;
        return false;
    }

    public static void SignalExistingInstance()
    {
        try
        {
            using var existing = EventWaitHandle.OpenExisting(ShowEventName);
            existing.Set();
        }
        catch
        {
            // Running instance is between start/exit; nothing useful to do.
        }
    }

    /// <summary>Blocks a background thread; invokes <paramref name="onShow"/> per signal.</summary>
    public static void ListenForShowRequests(Action onShow)
    {
        if (_showEvent is null) return;
        var thread = new Thread(() =>
        {
            while (_showEvent.WaitOne())
            {
                try { onShow(); } catch { /* never kill the listener */ }
            }
        })
        { IsBackground = true, Name = "SingleInstanceListener" };
        thread.Start();
    }
}
