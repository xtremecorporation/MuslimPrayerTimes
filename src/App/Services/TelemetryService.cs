using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace PrayerTimes.App.Services;

/// <summary>
/// Anonymous usage numbers for the control panel (panel/README.md).
/// Only counts: a random install id, app version, language, country/city
/// from settings, feature events (player reciter/surah) and crash reports.
/// Never a name or personal data. Off switch in Settings → General, and
/// nothing is sent until the panel is deployed (AppInfo.PanelBaseUrl).
/// </summary>
public sealed class TelemetryService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly SettingsService _settings;
    private Timer? _heartbeat;

    public TelemetryService(SettingsService settings) => _settings = settings;

    public void Start()
    {
        var current = _settings.Current;
        if (string.IsNullOrWhiteSpace(current.InstallId))
        {
            current.InstallId = Guid.NewGuid().ToString("N");
            _settings.Save();
            Send("install", null);
        }
        Send("heartbeat", null);
        _heartbeat = new Timer(_ => Send("heartbeat", null),
            null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
        SendPendingCrash();
    }

    public void PlayerPlayed(string reciterId, int surah) =>
        Send("player", new Dictionary<string, object>
        {
            ["reciter"] = reciterId,
            ["surah"] = surah,
        });

    private void SendPendingCrash()
    {
        try
        {
            var path = CrashLog.CrashLogPath;
            if (!File.Exists(path)) return;
            var text = File.ReadAllText(path);
            if (text.Length > 4000) text = text[^4000..];
            Send("crash", new Dictionary<string, object> { ["report"] = text });
            File.Delete(path);
        }
        catch { /* best effort */ }
    }

    private void Send(string eventName, Dictionary<string, object>? data)
    {
        if (string.IsNullOrWhiteSpace(AppInfo.PanelBaseUrl)) return;
        if (!_settings.Current.TelemetryEnabled) return;
        var current = _settings.Current;
        var payload = new Dictionary<string, object?>
        {
            ["installId"] = current.InstallId,
            ["event"] = eventName,
            ["version"] = AppInfo.Version,
            ["language"] = current.LanguageCode,
            ["country"] = current.CountryCode,
            ["city"] = current.CityName,
            ["data"] = data,
        };
        _ = Task.Run(async () =>
        {
            try
            {
                using var content = new StringContent(
                    JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                await Http.PostAsync(
                    AppInfo.PanelBaseUrl.TrimEnd('/') + "/api/telemetry", content);
            }
            catch { /* offline etc. — numbers are best-effort */ }
        });
    }
}
