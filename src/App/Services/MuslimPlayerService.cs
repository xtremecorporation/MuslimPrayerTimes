using System.Text.Json;
using PrayerTimes.App.Models;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace PrayerTimes.App.Services;

/// <summary>What the Muslim Player is currently playing (one track at a time).</summary>
public sealed record PlayerTrack(
    string CategoryId,
    string Title,
    string Subtitle,
    string StreamUrl,
    string LocalPath,
    int? SurahNumber,
    string? ReciterId,
    string? ItemId = null);

/// <summary>
/// Muslim Player playback + downloads. Categories/reciters/items come from the
/// GitHub catalog (see PlayerCategory), so new content appears without an app
/// update. Quran audio streams from the catalog URL (AlQuran Cloud / Islamic
/// Network CDN — their terms allow streaming and downloading for personal and
/// educational use; see docs/player-sources.md) and can be saved into the user
/// data folder for offline listening. Separate MediaPlayer from the adhan
/// player; when the adhan starts, the player pauses.
/// </summary>
public sealed class MuslimPlayerService : IDisposable
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };

    private readonly SettingsService _settings;
    private MediaPlayer? _player;
    private List<SurahInfo>? _surahs;

    public PlayerTrack? Current { get; private set; }
    public bool IsPlaying { get; private set; }

    /// <summary>Raised on play/pause/track change/download state change.</summary>
    public event EventHandler? StateChanged;

    public MuslimPlayerService(SettingsService settings) => _settings = settings;

    private string DownloadsDirectory => _settings.SubDirectory("MuslimPlayer");

    // ------------------------------------------------------------------ surahs

    /// <summary>The 114 surahs (bundled Assets/surahs.json).</summary>
    public IReadOnlyList<SurahInfo> Surahs
    {
        get
        {
            if (_surahs is null)
            {
                try
                {
                    var path = Path.Combine(AppContext.BaseDirectory, "Assets", "surahs.json");
                    _surahs = JsonSerializer.Deserialize<List<SurahInfo>>(
                        File.ReadAllText(path),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                        ?? new List<SurahInfo>();
                }
                catch (Exception ex)
                {
                    CrashLog.Log("MuslimPlayer.Surahs", ex);
                    _surahs = new List<SurahInfo>();
                }
            }
            return _surahs;
        }
    }

    // ------------------------------------------------------------------ tracks

    public PlayerTrack TrackForSurah(PlayerCategory category, PlayerReciter reciter,
        SurahInfo surah, string languageCode) => new(
        category.Id,
        $"{surah.Number}. {surah.NameTransliteration}",
        reciter.NameFor(languageCode),
        reciter.UrlForSurah(surah.Number),
        Path.Combine(DownloadsDirectory, SafeName(reciter.Id), $"{surah.Number:000}.mp3"),
        surah.Number,
        reciter.Id);

    public PlayerTrack TrackForItem(PlayerCategory category, PlayerItem item,
        string languageCode) => new(
        category.Id,
        item.NameFor(languageCode),
        category.NameFor(languageCode),
        SoundCatalogService.ResolvePlayerFileUrl(item.File),
        Path.Combine(DownloadsDirectory, SafeName(category.Id),
            SafeName(item.Id) + ExtensionOf(item.File)),
        null,
        null,
        item.Id);

    public bool IsDownloaded(PlayerTrack track) => File.Exists(track.LocalPath);

    // ------------------------------------------------------------------ playback

    private MediaPlayer? Player
    {
        get
        {
            if (_player is null)
            {
                try
                {
                    _player = new MediaPlayer();
                    _player.MediaEnded += (_, _) =>
                    {
                        IsPlaying = false;
                        StateChanged?.Invoke(this, EventArgs.Empty);
                        TrackEnded?.Invoke(this, EventArgs.Empty);
                    };
                    _player.MediaFailed += (_, _) =>
                    {
                        IsPlaying = false;
                        StateChanged?.Invoke(this, EventArgs.Empty);
                    };
                }
                catch (Exception ex)
                {
                    CrashLog.Log("MuslimPlayer.MediaPlayer", ex);
                    return null;
                }
            }
            return _player;
        }
    }

    /// <summary>Raised when a track finishes naturally (page auto-advances).</summary>
    public event EventHandler? TrackEnded;

    public TimeSpan Position => _player?.PlaybackSession.Position ?? TimeSpan.Zero;

    public TimeSpan Duration => _player?.PlaybackSession.NaturalDuration ?? TimeSpan.Zero;

    /// <summary>Plays a track: the saved file when downloaded, otherwise the stream.</summary>
    public bool Play(PlayerTrack track)
    {
        try
        {
            if (Player is not { } player) return false;
            Current = track;
            // Downloaded file first, then the silent background cache
            // (instant start), then the stream.
            Uri source;
            if (IsDownloaded(track))
                source = new Uri(track.LocalPath);
            else if (track.ItemId is not null &&
                     AppServices.PlayerCache.TryGetCached(track.ItemId, out var cached))
                source = new Uri(cached);
            else
                source = new Uri(track.StreamUrl);
            if (track.ReciterId is not null && track.SurahNumber is { } surah)
                AppServices.Telemetry.PlayerPlayed(track.ReciterId, surah);
            player.Source = MediaSource.CreateFromUri(source);
            player.Play();
            IsPlaying = true;
            StateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch (Exception ex)
        {
            CrashLog.Log("MuslimPlayer.Play", ex);
            IsPlaying = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
            return false;
        }
    }

    public void TogglePlayPause()
    {
        if (_player is null || Current is null) return;
        try
        {
            if (IsPlaying)
            {
                _player.Pause();
                IsPlaying = false;
            }
            else
            {
                _player.Play();
                IsPlaying = true;
            }
        }
        catch (Exception ex)
        {
            CrashLog.Log("MuslimPlayer.TogglePlayPause", ex);
        }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Pause()
    {
        if (!IsPlaying) return;
        try { _player?.Pause(); } catch { /* torn down */ }
        IsPlaying = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Seek(TimeSpan position)
    {
        try
        {
            if (_player is not null) _player.PlaybackSession.Position = position;
        }
        catch { /* not seekable yet */ }
    }

    // ------------------------------------------------------------------ downloads

    /// <summary>
    /// Saves a track for offline listening (progress 0..1). The file lands in the
    /// user data folder only after a complete download; a partial file is removed.
    /// </summary>
    public async Task DownloadAsync(PlayerTrack track,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        if (IsDownloaded(track)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(track.LocalPath)!);
        var tempPath = track.LocalPath + ".download";
        try
        {
            using var response = await Http.GetAsync(track.StreamUrl,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? 0;

            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = File.Create(tempPath))
            {
                var buffer = new byte[81920];
                long copied = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    copied += read;
                    if (total > 0) progress?.Report(Math.Min(1.0, (double)copied / total));
                }
            }

            File.Move(tempPath, track.LocalPath, overwrite: true);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* best effort */ }
            throw;
        }
    }

    public void DeleteDownload(PlayerTrack track)
    {
        try { if (File.Exists(track.LocalPath)) File.Delete(track.LocalPath); }
        catch { /* in use; next download overwrites */ }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string SafeName(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            value = value.Replace(c, '-');
        return string.IsNullOrWhiteSpace(value) ? "item" : value;
    }

    private static string ExtensionOf(string file)
    {
        var ext = Path.GetExtension(file.Split('?')[0]);
        return string.IsNullOrWhiteSpace(ext) ? ".mp3" : ext;
    }

    public void Dispose()
    {
        try { _player?.Pause(); } catch { /* torn down */ }
        _player?.Dispose();
    }
}
