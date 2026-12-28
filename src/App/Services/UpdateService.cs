using Velopack;
using Velopack.Sources;

namespace PrayerTimes.App.Services;

/// <summary>
/// Velopack auto-update. The feed is the GitHub Releases "latest download" folder
/// addressed directly (SimpleWebSource reads releases.win.json + .nupkg files from it):
/// plain HTTPS downloads, NO GitHub API, so no rate limit (PLAY'S lesson).
/// Only the changed parts download (delta packages). Flow: check on start + every
/// 6 hours -> download in the background -> tray offers "Restart to update" / "Later";
/// "Later" applies on next exit/start.
/// </summary>
public sealed class UpdateService
{
    private readonly SettingsService _settings;
    private readonly UpdateManager? _manager;
    private UpdateInfo? _pendingUpdate;

    public event EventHandler? UpdateReadyToInstall;
    public event EventHandler? StateChanged;

    public bool IsChecking { get; private set; }
    public bool IsDownloading { get; private set; }
    public int DownloadPercent { get; private set; }
    public string? PendingVersion => _pendingUpdate?.TargetFullRelease.Version.ToString();
    public bool HasPendingUpdate => _pendingUpdate is not null;

    /// <summary>False in a dev build (not installed through Velopack): checks are skipped.</summary>
    public bool IsInstalled => _manager?.IsInstalled ?? false;

    public string CurrentVersion =>
        _manager?.CurrentVersion?.ToString() ?? AppInfo.Version;

    public UpdateService(SettingsService settings)
    {
        _settings = settings;
        try
        {
            _manager = new UpdateManager(new SimpleWebSource(AppInfo.UpdateFeedUrl));
        }
        catch (Exception ex)
        {
            // Not a Velopack-installed layout (dev run, moved folder): updates off,
            // everything else keeps working.
            CrashLog.Log("UpdateService.UpdateManager", ex);
            _manager = null;
        }
    }

    /// <summary>
    /// Checks the feed and, when a newer version exists, downloads it in the background.
    /// Returns a short status key for the About panel ("upToDate" | "downloaded" |
    /// "notInstalled" | "failed"). Never throws.
    /// </summary>
    public async Task<string> CheckAndDownloadAsync(bool manual)
    {
        if (IsChecking || IsDownloading) return "busy";
        if (_manager is null || !_manager.IsInstalled) return "notInstalled";

        IsChecking = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
        try
        {
            var update = await _manager.CheckForUpdatesAsync();
            _settings.Current.LastUpdateCheckUtc = DateTimeOffset.UtcNow;
            _settings.Save();

            if (update is null) return "upToDate";

            IsDownloading = true;
            DownloadPercent = 0;
            StateChanged?.Invoke(this, EventArgs.Empty);
            await _manager.DownloadUpdatesAsync(update, percent =>
            {
                DownloadPercent = percent;
                StateChanged?.Invoke(this, EventArgs.Empty);
            });

            _pendingUpdate = update;
            UpdateReadyToInstall?.Invoke(this, EventArgs.Empty);
            return "downloaded";
        }
        catch
        {
            // Offline / feed missing / download failed: the current version keeps
            // running and the next scheduled check retries (plan: fallback).
            return "failed";
        }
        finally
        {
            IsChecking = false;
            IsDownloading = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>"Restart to update" from the tray menu / About panel.</summary>
    public void RestartToUpdate()
    {
        if (_pendingUpdate is null || _manager is null) return;
        _manager.ApplyUpdatesAndRestart(_pendingUpdate);
    }

    /// <summary>
    /// "Later": Velopack applies the downloaded update when this process exits,
    /// so it is in place on the next start without another download.
    /// </summary>
    public void ApplyOnExit()
    {
        if (_pendingUpdate is null || _manager is null) return;
        _manager.WaitExitThenApplyUpdates(_pendingUpdate, silent: true, restart: false);
    }
}
