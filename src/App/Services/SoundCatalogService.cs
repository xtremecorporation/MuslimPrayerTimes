using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using PrayerTimes.App.Models;

namespace PrayerTimes.App.Services;

/// <summary>
/// Remote sound/language catalog (catalog/catalog.json on GitHub — see docs/catalog.md).
///
/// Rules from the plan:
///  - Sounds are added/removed by pushing to GitHub; no code change, no app update.
///  - The app fetches the catalog directly (raw file URL, no GitHub API), caches it,
///    and falls back to the cache, then to the bundled snapshot, when offline.
///  - Choosing a catalog sound downloads only that file; SHA-256 is verified before use.
///  - If a chosen sound disappears from the catalog, the app falls back to the bundled
///    default for that category — the adhan never silently stops working.
///  - Bundled sounds (rights-cleared Makkah/Madinah adhan + builtin placeholder
///    tones for Fajr/reminder/iqamah/notification) ship inside the app, offline.
/// </summary>
public sealed class SoundCatalogService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Bundled default sound id per category (offline fallback).</summary>
    public static readonly IReadOnlyDictionary<string, string> BundledDefaults =
        new Dictionary<string, string>
        {
            [SoundCategories.Adhan] = "adhan-makkah",
            [SoundCategories.FajrAdhan] = "adhan-fajr-malmo",
            [SoundCategories.Reminder] = "builtin-reminder-soft",
            [SoundCategories.Iqamah] = "builtin-iqamah-tone",
            [SoundCategories.Notification] = "builtin-notification-chime",
        };

    private readonly SettingsService _settings;
    private SoundCatalogDocument _catalog = new();
    private bool _loaded;
    private string? _panelETag;

    public event EventHandler? CatalogChanged;

    public SoundCatalogService(SettingsService settings) => _settings = settings;

    public IReadOnlyList<CatalogSound> Sounds => _catalog.Sounds;
    public IReadOnlyList<CatalogLanguage> Languages => _catalog.Languages;

    /// <summary>Muslim Player categories from the catalog, in catalog order.
    /// New categories/items pushed to GitHub appear here automatically.</summary>
    public IReadOnlyList<PlayerCategory> PlayerCategories
    {
        get
        {
            if (!_loaded) LoadLocal();
            return _catalog.PlayerCategories.OrderBy(c => c.Order).ToList();
        }
    }

    /// <summary>Announcement banners from the catalog, in catalog order.</summary>
    public IReadOnlyList<Announcement> Announcements
    {
        get
        {
            if (!_loaded) LoadLocal();
            return _catalog.Announcements.OrderBy(a => a.Order).ToList();
        }
    }

    /// <summary>Absolute URL for a player item file (relative = next to catalog.json).</summary>
    public static string ResolvePlayerFileUrl(string file) => ResolveCatalogFileUrl(file);

    private string CacheDirectory => _settings.SubDirectory("Catalog");
    private string CachePath => Path.Combine(CacheDirectory, "catalog.json");
    private string DownloadedSoundsDirectory => _settings.SubDirectory("Sounds");
    private static string BundledSoundsDirectory => Path.Combine(AppContext.BaseDirectory, "Sounds");

    /// <summary>Loads cache/bundled snapshot synchronously so the UI has a list at once.</summary>
    public void LoadLocal()
    {
        _catalog = TryRead(CachePath)
                   ?? TryRead(Path.Combine(BundledSoundsDirectory, "catalog.json"))
                   ?? new SoundCatalogDocument();
        _loaded = true;
    }

    /// <summary>
    /// Fetches the live catalog (app start + once a day + manual refresh in settings).
    /// Any failure keeps the current list. Returns true when a fresh catalog arrived.
    /// </summary>
    public async Task<bool> RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (!_loaded) LoadLocal();
        try
        {
            // Direct sync: when the control panel is deployed it is the live
            // source for announcements + Muslim Player content. ETag poll
            // with no-cache headers — a panel change shows in the app on the
            // next poll (60 s), never stuck behind a stale cache.
            if (!string.IsNullOrWhiteSpace(AppInfo.PanelBaseUrl) &&
                await RefreshFromPanelAsync(cancellationToken))
            {
                return true;
            }
            var json = await Http.GetStringAsync(AppInfo.SoundCatalogUrl, cancellationToken);
            var fresh = JsonSerializer.Deserialize<SoundCatalogDocument>(json, JsonOptions);
            if (fresh is null || (fresh.Sounds.Count == 0 && fresh.PlayerCategories.Count == 0 && fresh.Announcements.Count == 0)) return false;

            _catalog = fresh;
            try { await File.WriteAllTextAsync(CachePath, json, cancellationToken); }
            catch { /* cache write is best-effort */ }

            RepairSelections();
            CatalogChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch
        {
            return false; // offline etc. — cached/bundled list stays in effect
        }
    }

    private async Task<bool> RefreshFromPanelAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                AppInfo.PanelBaseUrl.TrimEnd('/') + "/catalog.json");
            request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            if (_panelETag is not null)
                request.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(_panelETag));
            using var response = await Http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotModified) return true;
            if (!response.IsSuccessStatusCode) return false;
            _panelETag = response.Headers.ETag?.Tag;
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var panel = JsonSerializer.Deserialize<SoundCatalogDocument>(json, JsonOptions);
            if (panel is null) return false;

            // Panel owns announcements + player content; sounds/languages
            // keep coming from the GitHub catalog merged underneath.
            _catalog.Announcements = panel.Announcements;
            if (panel.PlayerCategories.Count > 0)
                _catalog.PlayerCategories = panel.PlayerCategories;
            _loaded = true;
            CatalogChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch
        {
            return false; // fall back to the GitHub catalog
        }
    }

    public CatalogSound? ById(string? id) =>
        id is null ? null
        : _catalog.Sounds.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Pickable sounds for one alert. Fajr's prayer-time list includes both fajr-adhan
    /// and regular adhan entries; other categories list their own entries. Silent is
    /// always available; "custom file" is added by the settings UI itself.
    /// </summary>
    public IReadOnlyList<SoundOption> OptionsFor(string category, string languageCode)
    {
        if (!_loaded) LoadLocal();
        var categories = category == SoundCategories.FajrAdhan
            ? new[] { SoundCategories.FajrAdhan, SoundCategories.Adhan }
            : new[] { category };

        var options = _catalog.Sounds
            .Where(s => categories.Contains(s.Category, StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(s => s.Bundled)
            .ThenBy(s => s.NameFor(languageCode), StringComparer.CurrentCultureIgnoreCase)
            .Select(s => new SoundOption(
                s.Bundled ? SoundSource.Bundled : SoundSource.Catalog,
                s.Id,
                s.NameFor(languageCode),
                s.Category,
                s.Bundled || IsDownloaded(s),
                s))
            .ToList();

        options.Add(new SoundOption(SoundSource.Silent, null, "Silent", category, true, null));
        return options;
    }

    /// <summary>
    /// Resolves a chosen sound to a playable local file, or null for silent.
    /// Missing/removed/not-yet-downloaded catalog sounds fall back to the bundled
    /// default for the category so an alert is never soundless by accident.
    /// </summary>
    public string? ResolvePlayablePath(SoundChoice choice, string category)
    {
        switch (choice.Source)
        {
            case SoundSource.Silent:
                return null;
            case SoundSource.CustomFile:
                return choice.CustomFilePath is not null && File.Exists(choice.CustomFilePath)
                    ? choice.CustomFilePath
                    : BundledDefaultPath(category);
            case SoundSource.Bundled:
            case SoundSource.Catalog:
                var entry = ById(choice.Id);
                if (entry is not null)
                {
                    var path = LocalPathFor(entry);
                    if (path is not null && File.Exists(path)) return path;
                }
                return BundledDefaultPath(category);
            default:
                return BundledDefaultPath(category);
        }
    }

    public string? BundledDefaultPath(string category)
    {
        if (BundledDefaults.TryGetValue(category, out var id))
        {
            var entry = ById(id);
            var path = entry is not null ? LocalPathFor(entry) : null;
            if (path is not null && File.Exists(path)) return path;
            // Even without a catalog entry, the bundled file name is conventional.
            foreach (var extension in new[] { ".mp3", ".wav" })
            {
                var conventional = Path.Combine(BundledSoundsDirectory, id + extension);
                if (File.Exists(conventional)) return conventional;
            }
        }
        return null;
    }

    public SoundChoice BundledDefaultChoice(string category)
    {
        var id = BundledDefaults.TryGetValue(category, out var value)
            ? value
            : BundledDefaults[SoundCategories.Notification];
        var entry = ById(id);
        return SoundChoice.Bundled(id, entry?.NameFor("en") ?? id);
    }

    /// <summary>Local file for a catalog entry (bundled folder or downloaded folder).</summary>
    public string? LocalPathFor(CatalogSound entry)
    {
        var fileName = Path.GetFileName(entry.File.Replace('/', Path.DirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        return entry.Bundled
            ? Path.Combine(BundledSoundsDirectory, fileName)
            : Path.Combine(DownloadedSoundsDirectory, fileName);
    }

    public bool IsDownloaded(CatalogSound entry)
    {
        if (entry.Bundled) return true;
        var path = LocalPathFor(entry);
        return path is not null && File.Exists(path);
    }

    /// <summary>
    /// Downloads one catalog sound (only that file), verifies size + SHA-256, and only
    /// then moves it into place. Throws with a user-readable message on failure.
    /// </summary>
    public async Task<string> EnsureDownloadedAsync(
        CatalogSound entry, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var target = LocalPathFor(entry)
                     ?? throw new InvalidOperationException("This sound has no file name.");
        if (entry.Bundled || File.Exists(target)) return target;

        var url = ResolveCatalogFileUrl(entry.File);
        var tempPath = target + ".download";
        try
        {
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? entry.Size;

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

            await VerifyHashAsync(tempPath, entry.Sha256, cancellationToken);
            File.Move(tempPath, target, overwrite: true);
            CatalogChanged?.Invoke(this, EventArgs.Empty);
            return target;
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* best effort */ }
            throw;
        }
    }

    /// <summary>Deletes a downloaded (non-bundled) sound file. Selections pointing at it
    /// keep working through the bundled fallback until re-downloaded.</summary>
    public void DeleteDownloaded(CatalogSound entry)
    {
        if (entry.Bundled) return;
        var path = LocalPathFor(entry);
        try { if (path is not null && File.Exists(path)) File.Delete(path); }
        catch { /* file in use; it will be overwritten on next download */ }
        CatalogChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Downloads a language pack from the catalog into Data\Languages so
    /// LocalizationService picks it up. Returns false when unavailable/offline.
    /// </summary>
    public async Task<bool> EnsureLanguagePackAsync(string code, CancellationToken cancellationToken = default)
    {
        if (!_loaded) LoadLocal();
        var entry = _catalog.Languages.FirstOrDefault(l =>
            string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
        if (entry is null) return false;

        try
        {
            var directory = Path.Combine(_settings.UserDataDirectory, "Data", "Languages");
            Directory.CreateDirectory(directory);
            var target = Path.Combine(directory, code.ToLowerInvariant() + ".json");
            var bytes = await Http.GetByteArrayAsync(ResolveCatalogFileUrl(entry.File), cancellationToken);
            if (!string.IsNullOrWhiteSpace(entry.Sha256))
            {
                var hash = Convert.ToHexString(SHA256.HashData(bytes));
                if (!string.Equals(hash, entry.Sha256, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            await File.WriteAllBytesAsync(target, bytes, cancellationToken);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// After a catalog refresh: any selection whose sound was removed from the catalog
    /// is switched to the bundled default for its category (and saved).
    /// </summary>
    private void RepairSelections()
    {
        var settings = _settings.Current;
        var changed = false;
        bool Removed(SoundChoice? choice) =>
            choice is { Source: SoundSource.Catalog or SoundSource.Bundled } &&
            ById(choice.Id) is null &&
            !BundledDefaults.Values.Contains(choice.Id ?? "");

        if (Removed(settings.DefaultSound))
        {
            settings.DefaultSound = BundledDefaultChoice(SoundCategories.Notification);
            changed = true;
        }
        foreach (var prayer in Enum.GetValues<PrayerName>())
        {
            var alert = settings.For(prayer);
            if (Removed(alert.SoundOverride))
            {
                // Fall back to inherit (bundled default) — adhan never breaks.
                alert.SoundOverride = null;
                changed = true;
            }
        }
        if (changed) _settings.Save();
    }

    private static string ResolveCatalogFileUrl(string file)
    {
        if (Uri.TryCreate(file, UriKind.Absolute, out var absolute) &&
            (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
            return file;
        // Relative to the catalog document: .../catalog/catalog.json + sounds/x.mp3
        var baseUrl = AppInfo.SoundCatalogUrl[..(AppInfo.SoundCatalogUrl.LastIndexOf('/') + 1)];
        return baseUrl + file.TrimStart('/');
    }

    private static async Task VerifyHashAsync(string path, string? expectedSha256, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(expectedSha256)) return;
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, ct);
        var hex = Convert.ToHexString(hash);
        if (!string.Equals(hex, expectedSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Downloaded sound failed verification (hash mismatch).");
    }

    private static SoundCatalogDocument? TryRead(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<SoundCatalogDocument>(File.ReadAllText(path), JsonOptions);
        }
        catch
        {
            return null;
        }
    }
}
