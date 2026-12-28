using System.Runtime.InteropServices;
using System.Text;

namespace PrayerTimes.App.Services;

/// <summary>
/// Last-resort diagnostics. A tray app that dies silently is impossible to support,
/// so every startup milestone and every unhandled exception is appended to:
///   %LocalAppData%\MuslimPrayerTimes\startup.log  (milestones, last runs)
///   %LocalAppData%\MuslimPrayerTimes\crash.log    (exceptions with stack traces)
/// A fatal startup failure also shows a plain MessageBox naming the log file, so the
/// user sees *something* instead of a spinner that vanishes. Logging never throws.
/// </summary>
public static class CrashLog
{
    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MuslimPrayerTimes");

    public static string CrashLogPath => Path.Combine(LogDirectory, "crash.log");
    public static string StartupLogPath => Path.Combine(LogDirectory, "startup.log");

    /// <summary>True when launched with --smoke-test (CI): startup must complete and exit 0.</summary>
    public static bool SmokeTest { get; set; }

    public static void Milestone(string message)
    {
        Append(StartupLogPath, $"{DateTimeOffset.Now:u} {message}");
    }

    public static void Log(string context, Exception? exception)
    {
        var text = new StringBuilder();
        text.AppendLine($"{DateTimeOffset.Now:u} [{context}]");
        text.AppendLine(exception?.ToString() ?? "(no exception object)");
        text.AppendLine();
        Append(CrashLogPath, text.ToString());
        Append(StartupLogPath, $"{DateTimeOffset.Now:u} CRASH [{context}] {exception?.GetType().Name}: {exception?.Message}");
    }

    /// <summary>Registers process-wide handlers. Call first thing in Main.</summary>
    public static void InstallGlobalHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log("AppDomain.UnhandledException", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log("UnobservedTaskException", e.Exception);
            e.SetObserved();
        };
    }

    /// <summary>Plain Win32 message box — works even when WinUI itself failed to start.</summary>
    public static void ShowFatalDialog(string context, Exception exception)
    {
        if (SmokeTest) return; // CI must never block on a dialog
        try
        {
            var message =
                $"{AppInfo.AppName} could not start.\n\n" +
                $"{exception.GetType().Name}: {exception.Message}\n\n" +
                $"Details were saved to:\n{CrashLogPath}\n\n" +
                "Please send that file to the developer so this can be fixed.";
            MessageBoxW(IntPtr.Zero, message, AppInfo.AppName, 0x10 /* MB_ICONERROR */);
        }
        catch { /* dialog is best-effort; the log already has the details */ }
    }

    private static void Append(string path, string text)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            // Keep the logs small: rotate at ~512 KB (one .old copy).
            var info = new FileInfo(path);
            if (info.Exists && info.Length > 512 * 1024)
                File.Move(path, path + ".old", overwrite: true);
            File.AppendAllText(path, text + Environment.NewLine);
        }
        catch { /* logging must never crash the app */ }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
}
