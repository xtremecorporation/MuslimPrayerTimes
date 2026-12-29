using System.Net.Http;
using PrayerTimes.App.Models;

namespace PrayerTimes.App.Services;

/// <summary>
/// Plugin-style content + silent background cache (Rayhan, 2026-12-29):
/// the installer stays light, content downloads only when needed, and small
/// Muslim Player items the panel marks "cache" are quietly saved in the
/// background so they play instantly when opened. Limits keep it invisible:
/// one file at a time, max 20 MB per file, max 200 MB total, oldest files
/// are removed first, and Settings can turn it off or clear it.
/// </summary>
public sealed class PlayerCacheService
{
    public const long MaxTotalBytes = 200L * 1024 * 1024;
    public const long MaxFileBytes = 20L * 1024 * 1024;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    private readonly SettingsService _settings;
    private int _running;

    public PlayerCacheService(SettingsService settings) => _settings = settings;

    public string CacheDirectory => _settings.SubDirectory("PlayerCache");

    public string PathFor(string itemId) =>
        Path.Combine(CacheDirectory, Sanitize(itemId) + ".mp3");

    public bool TryGetCached(string itemId, out string path)
    {
        path = PathFor(itemId);
        if (!File.Exists(path)) return false;
        try { File.SetLastAccessTimeUtc(path, DateTime.UtcNow); } catch { }
        return true;
    }

    public long TotalBytes()
    {
        try
        {
            return Directory.EnumerateFiles(CacheDirectory)
                .Sum(f => new FileInfo(f).Length);
        }
        catch { return 0; }
    }

    public void Clear()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(CacheDirectory))
                File.Delete(file);
        }
        catch { /* best effort */ }
    }

    /// <summary>Queues background caching of marked, targeted items. Never blocks the UI.</summary>
    public void PrefetchInBackground(IReadOnlyList<PlayerCategory> categories)
    {
        if (!_settings.Current.BackgroundCacheEnabled) return;
        if (Interlocked.Exchange(ref _running, 1) == 1) return;
        var current = _settings.Current;
        var items = categories
            .Where(c => Targeting.Matches(c.Countries, c.Cities, c.Languages,
                current.CountryCode, current.CityName, current.LanguageCode))
            .SelectMany(c => c.Items)
            .Where(i => i.Cache && i.Size is > 0 and <= MaxFileBytes)
            .Where(i => Targeting.Matches(i.Countries, i.Cities, i.Languages,
                current.CountryCode, current.CityName, current.LanguageCode))
            .ToList();
        _ = Task.Run(async () =>
        {
            try
            {
                foreach (var item in items)
                {
                    if (!_settings.Current.BackgroundCacheEnabled) break;
                    var path = PathFor(item.Id);
                    if (File.Exists(path)) continue;
                    if (TotalBytes() + item.Size > MaxTotalBytes) EvictOldest(item.Size);
                    if (TotalBytes() + item.Size > MaxTotalBytes) continue;
                    try
                    {
                        var url = SoundCatalogService.ResolvePlayerFileUrl(item.File);
                        var bytes = await Http.GetByteArrayAsync(url);
                        if (bytes.LongLength > MaxFileBytes) continue;
                        var temp = path + ".tmp";
                        await File.WriteAllBytesAsync(temp, bytes);
                        File.Move(temp, path, overwrite: true);
                    }
                    catch { /* one item failing never stops the rest */ }
                    await Task.Delay(TimeSpan.FromSeconds(2)); // stay invisible
                }
            }
            finally
            {
                Interlocked.Exchange(ref _running, 0);
            }
        });
    }

    private void EvictOldest(long neededBytes)
    {
        try
        {
            var files = Directory.EnumerateFiles(CacheDirectory)
                .Select(f => new FileInfo(f))
                .OrderBy(f => f.LastAccessTimeUtc)
                .ToList();
            foreach (var file in files)
            {
                if (TotalBytes() + neededBytes <= MaxTotalBytes) break;
                file.Delete();
            }
        }
        catch { /* best effort */ }
    }

    private static string Sanitize(string id) =>
        string.Concat(id.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '_'));
}
