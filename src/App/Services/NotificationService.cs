using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace PrayerTimes.App.Services;

/// <summary>
/// Windows toast notifications via AppNotificationManager (Windows App SDK).
/// Works unpackaged/self-contained after Register(). If toasts are unavailable
/// (disabled in Windows settings, registration failure), the caller falls back to a
/// tray balloon + panel highlight — see <see cref="FallbackBalloon"/>.
/// </summary>
public sealed class NotificationService
{
    private bool _registered;

    /// <summary>Set by App: shows a tray balloon when a toast cannot be shown.</summary>
    public Action<string, string>? FallbackBalloon { get; set; }

    /// <summary>Raised when the user clicks a toast button: "stop" | "open" | "settings".</summary>
    public event EventHandler<string>? ActionInvoked;

    public void Register()
    {
        if (_registered) return;
        try
        {
            AppNotificationManager.Default.NotificationInvoked += OnNotificationInvoked;
            AppNotificationManager.Default.Register();
            _registered = true;
        }
        catch
        {
            _registered = false; // toasts unavailable; balloon fallback will be used
        }
    }

    public void Unregister()
    {
        if (!_registered) return;
        try
        {
            AppNotificationManager.Default.NotificationInvoked -= OnNotificationInvoked;
            AppNotificationManager.Default.Unregister();
        }
        catch { /* shutting down anyway */ }
        _registered = false;
    }

    /// <summary>
    /// Shows a toast. <paramref name="withStopButton"/> adds the adhan Stop button;
    /// clicking the toast body opens the panel. Returns false if the balloon fallback ran.
    /// </summary>
    public bool Show(string title, string body, string tag, bool withStopButton = false)
    {
        if (_registered)
        {
            try
            {
                var builder = new AppNotificationBuilder()
                    .AddText(title)
                    .AddText(body)
                    .SetTag(tag)
                    .SetGroup("prayer-alerts")
                    .AddArgument("action", "open");
                if (withStopButton)
                {
                    builder.AddButton(new AppNotificationButton("Stop")
                        .AddArgument("action", "stop"));
                }
                AppNotificationManager.Default.Show(builder.BuildNotification());
                return true;
            }
            catch
            {
                // fall through to balloon
            }
        }
        FallbackBalloon?.Invoke(title, body);
        return false;
    }

    private void OnNotificationInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
    {
        var action = args.Arguments.TryGetValue("action", out var value) ? value : "open";
        ActionInvoked?.Invoke(this, action);
    }
}
