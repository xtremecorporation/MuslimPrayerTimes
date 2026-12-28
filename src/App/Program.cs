using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace PrayerTimes.App;

/// <summary>
/// Custom entry point (DISABLE_XAML_GENERATED_MAIN is set in the csproj).
/// Velopack MUST run first: when Windows launches the exe with Velopack's install/update/
/// uninstall hooks, VelopackApp.Run() handles them and exits before any UI starts.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build()
            .OnFirstRun(_ => { /* first-run flag is handled via settings (SetupCompleted) */ })
            .Run();

        // Single instance: a second launch just asks the running copy to show its panel.
        if (!SingleInstance.TryAcquire())
        {
            SingleInstance.SignalExistingInstance();
            return;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            var app = new App();
        });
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
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
            return false;
        }
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        return true;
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
