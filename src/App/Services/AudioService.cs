using Windows.Media.Core;
using Windows.Media.Playback;

namespace PrayerTimes.App.Services;

/// <summary>
/// In-app audio playback with Windows.Media.Playback — the full adhan plays inside the
/// app (no toast-sound length limit), with Stop, preview, per-prayer volume and fade-in.
/// One player: starting a new sound stops the previous one.
/// </summary>
public sealed class AudioService : IDisposable
{
    private MediaPlayer? _player;
    private System.Threading.Timer? _fadeTimer;
    private double _targetVolume = 0.9;

    public bool IsPlaying { get; private set; }
    public string? NowPlayingLabel { get; private set; }

    /// <summary>Raised when playback starts/stops/ends (UI shows/hides the Stop button).</summary>
    public event EventHandler? PlaybackStateChanged;

    /// <summary>Created lazily on first play: MediaPlayer construction failure
    /// (missing media stack etc.) must never stop the app from starting.</summary>
    private MediaPlayer? Player
    {
        get
        {
            if (_player is null)
            {
                try
                {
                    _player = new MediaPlayer();
                    _player.MediaEnded += (_, _) => OnPlaybackFinished();
                    _player.MediaFailed += (_, _) => OnPlaybackFinished();
                }
                catch (Exception ex)
                {
                    CrashLog.Log("AudioService.MediaPlayer", ex);
                    return null;
                }
            }
            return _player;
        }
    }

    /// <summary>
    /// Plays a local audio file. Returns false when the file is missing/unplayable so the
    /// caller can fall back to a toast + panel warning (plan: fallback behaviour).
    /// </summary>
    public bool Play(string? filePath, string label, double volume, int fadeInSeconds)
    {
        Stop();
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            CrashLog.Milestone($"AudioService.Play: file missing: {filePath ?? "(null)"}");
            return false;
        }

        try
        {
            if (Player is not { } player) return false;
            _targetVolume = Math.Clamp(volume, 0.0, 1.0);
            player.Source = MediaSource.CreateFromUri(new Uri(filePath));
            player.Volume = fadeInSeconds > 0 ? 0.0 : _targetVolume;
            NowPlayingLabel = label;
            IsPlaying = true;
            player.Play();
            if (fadeInSeconds > 0) StartFadeIn(fadeInSeconds);
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch (Exception ex)
        {
            CrashLog.Log("AudioService.Play", ex);
            IsPlaying = false;
            NowPlayingLabel = null;
            return false;
        }
    }

    public void Stop()
    {
        _fadeTimer?.Dispose();
        _fadeTimer = null;
        if (_player is null) return;
        if (!IsPlaying && _player.Source is null) return;
        try
        {
            _player.Pause();
            _player.Source = null;
        }
        catch { /* player already torn down */ }
        IsPlaying = false;
        NowPlayingLabel = null;
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void StartFadeIn(int seconds)
    {
        var steps = Math.Max(1, seconds * 10); // 100 ms steps
        var step = 0;
        _fadeTimer = new System.Threading.Timer(_ =>
        {
            step++;
            var fraction = Math.Min(1.0, (double)step / steps);
            try { if (_player is not null) _player.Volume = _targetVolume * fraction; } catch { /* stopped */ }
            if (fraction >= 1.0)
            {
                _fadeTimer?.Dispose();
                _fadeTimer = null;
            }
        }, null, 100, 100);
    }

    private void OnPlaybackFinished()
    {
        _fadeTimer?.Dispose();
        _fadeTimer = null;
        IsPlaying = false;
        NowPlayingLabel = null;
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        Stop();
        _player?.Dispose();
    }
}
