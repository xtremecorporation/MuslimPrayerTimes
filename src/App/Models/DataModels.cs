namespace PrayerTimes.App.Models;

/// <summary>One language of a country, as stored in countries.json.</summary>
public sealed class CountryLanguage
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

/// <summary>
/// One country from data/countries.json (250 countries, coordinator-produced).
/// Real format:
/// {
///   "code": "BD", "name": "Bangladesh", "capital": "Dhaka",
///   "flag": "flags/bd.svg",                    // SVG — shown with SvgImageSource
///   "languages": [{ "code": "bn", "name": "বাংলা" }, ...],
///   "method": "Karachi",                       // Diyanet | MuslimWorldLeague | ISNA |
///                                              // UmmAlQura | Egyptian | Karachi |
///                                              // Moonsighting | JAKIM | Kemenag | Manual
///   "madhab": "Hanafi",                        // Hanafi | Standard
///   "timezone": "Asia/Dhaka"                   // IANA id
/// }
/// </summary>
public sealed class Country
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Capital { get; set; }
    public string? Flag { get; set; }
    public List<CountryLanguage> Languages { get; set; } = new();
    public string? Method { get; set; }
    public string? Madhab { get; set; }
    public string? Timezone { get; set; }

    /// <summary>Absolute flag SVG path, filled in by DataLoader; null if no flag file.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? FlagPath { get; set; }
}

/// <summary>
/// One city from data/cities.json (34,340 cities, coordinator-produced).
/// Real format:
/// { "name": "Dhaka", "country": "BD", "lat": 23.8103, "lon": 90.4125,
///   "timezone": "Asia/Dhaka", "population": 10356500, "district": true /* BD districts */ }
/// </summary>
public sealed class City
{
    public string Name { get; set; } = "";
    public string Country { get; set; } = "";
    public double Lat { get; set; }
    public double Lon { get; set; }
    public string? Timezone { get; set; }
    public long Population { get; set; }
    /// <summary>True for Bangladesh's 64 district towns (data flag, not a name).</summary>
    [System.Text.Json.Serialization.JsonPropertyName("district")]
    public bool IsDistrict { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public string DistrictLabel => IsDistrict ? "District" : "";
}

/// <summary>A UI language. <see cref="TranslationAvailable"/> is false when no language
/// pack exists yet — the wizard/settings say so plainly and English is used meanwhile.</summary>
public sealed record LanguageInfo(string Code, string EnglishName, string NativeName, bool TranslationAvailable, bool IsRtl);

/// <summary>
/// One sound entry of the remote catalog (catalog/catalog.json — see docs/catalog.md).
/// Real schema:
/// {
///   "version": 1, "updated": "2026-12-29",
///   "sounds": [{
///     "id": "adhan-makkah", "category": "adhan",   // adhan | fajr-adhan | reminder | iqamah | notification
///     "names": { "en": "Makkah", "bn": "মক্কা" },
///     "file": "sounds/adhan-makkah.mp3",           // relative to the catalog URL
///     "sha256": "…", "size": 1234567, "durationSec": 210.5,
///     "bundled": false, "credit": "…", "license": "…"
///   }],
///   "languages": [{ "code": "ur", "name": "اردو", "file": "languages/ur.json",
///                   "sha256": "…", "version": 1 }]
/// }
/// Adding/removing entries on GitHub changes the in-app list with no app update.
/// Bundled entries (builtin-*.wav placeholder tones for now — real Makkah/Madinah
/// recordings are NOT included until their rights are verified) ship inside the app.
/// </summary>
public sealed class CatalogSound
{
    public string Id { get; set; } = "";
    public string Category { get; set; } = "";
    /// <summary>Localized names by language code ("en" required).</summary>
    public Dictionary<string, string> Names { get; set; } = new();
    public string File { get; set; } = "";
    public string? Sha256 { get; set; }
    public long Size { get; set; }
    public double DurationSec { get; set; }
    /// <summary>True when the file ships inside the app (works offline, never downloaded).</summary>
    public bool Bundled { get; set; }
    public string? Credit { get; set; }
    public string? License { get; set; }
    /// <summary>Targeting: empty = everywhere.</summary>
    public List<string> Countries { get; set; } = new();
    public List<string> Cities { get; set; } = new();
    public List<string> Languages { get; set; } = new();
    /// <summary>Panel may mark small items for silent background caching.</summary>
    public bool Cache { get; set; }

    public string NameFor(string languageCode) =>
        Names.TryGetValue(languageCode, out var name) ? name
        : Names.TryGetValue("en", out var en) ? en
        : Id;
}

/// <summary>One language-pack entry of catalog/catalog.json.</summary>
public sealed class CatalogLanguage
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string File { get; set; } = "";
    public string? Sha256 { get; set; }
    public int Version { get; set; }
}

/// <summary>The whole catalog document.</summary>
public sealed class SoundCatalogDocument
{
    public int Version { get; set; }
    public string? Updated { get; set; }
    public List<CatalogSound> Sounds { get; set; } = new();
    public List<CatalogLanguage> Languages { get; set; } = new();
    /// <summary>Muslim Player categories (catalog-driven, see PlayerCategory).</summary>
    public List<PlayerCategory> PlayerCategories { get; set; } = new();
    /// <summary>Announcement banners (catalog-driven, see Announcement).</summary>
    public List<Announcement> Announcements { get; set; } = new();
}

/// <summary>A sound the user can pick in settings: bundled, catalog, custom or silent.</summary>
public sealed record SoundOption(
    SoundSource Source,
    string? Id,
    string DisplayName,
    string Category,
    bool IsDownloaded,
    CatalogSound? CatalogEntry);

/// <summary>
/// One Muslim Player category from catalog/catalog.json ("playerCategories").
/// Catalog-driven: adding a category (or an item/reciter inside one) on GitHub makes
/// it appear in the Muslim Player automatically — no code change, no app update.
/// Kind "quran" = reciters + the 114-surah list; kind "audio-list" = a flat list of
/// playable/downloadable items (future categories: duas, lectures, ...).
/// </summary>
public sealed class PlayerCategory
{
    public string Id { get; set; } = "";
    /// <summary>"quran" | "audio-list". Unknown kinds are shown as audio-list.</summary>
    public string Kind { get; set; } = "audio-list";
    public int Order { get; set; }
    public Dictionary<string, string> Names { get; set; } = new();
    public List<PlayerReciter> Reciters { get; set; } = new();
    public List<PlayerItem> Items { get; set; } = new();
    /// <summary>Targeting: empty = everywhere (panel sets per country/city/language).</summary>
    public List<string> Countries { get; set; } = new();
    public List<string> Cities { get; set; } = new();
    public List<string> Languages { get; set; } = new();

    public string NameFor(string languageCode) =>
        Names.TryGetValue(languageCode, out var name) ? name
        : Names.TryGetValue("en", out var en) ? en
        : Id;
}

/// <summary>One Quran reciter in the catalog. The audio URL is built from
/// <see cref="UrlTemplate"/> with {surah} replaced by the surah number (1-114).</summary>
public sealed class PlayerReciter
{
    public string Id { get; set; } = "";
    public Dictionary<string, string> Names { get; set; } = new();
    /// <summary>e.g. https://cdn.islamic.network/quran/audio-surah/128/ar.alafasy/{surah}.mp3</summary>
    public string UrlTemplate { get; set; } = "";
    public string? Credit { get; set; }
    public string? License { get; set; }
    /// <summary>Targeting: empty = everywhere.</summary>
    public List<string> Countries { get; set; } = new();
    public List<string> Cities { get; set; } = new();
    public List<string> Languages { get; set; } = new();
    /// <summary>Panel may mark small items for silent background caching.</summary>
    public bool Cache { get; set; }

    public string NameFor(string languageCode) =>
        Names.TryGetValue(languageCode, out var name) ? name
        : Names.TryGetValue("en", out var en) ? en
        : Id;

    public string UrlForSurah(int surah) =>
        UrlTemplate.Replace("{surah}", surah.ToString(System.Globalization.CultureInfo.InvariantCulture));
}

/// <summary>One playable item of an "audio-list" player category.</summary>
public sealed class PlayerItem
{
    public string Id { get; set; } = "";
    public Dictionary<string, string> Names { get; set; } = new();
    /// <summary>Absolute https URL, or a path relative to the catalog document.</summary>
    public string File { get; set; } = "";
    public string? Sha256 { get; set; }
    public long Size { get; set; }
    public double DurationSec { get; set; }
    public string? Credit { get; set; }
    public string? License { get; set; }
    /// <summary>Targeting: empty = everywhere.</summary>
    public List<string> Countries { get; set; } = new();
    public List<string> Cities { get; set; } = new();
    public List<string> Languages { get; set; } = new();
    /// <summary>Panel may mark small items for silent background caching.</summary>
    public bool Cache { get; set; }

    public string NameFor(string languageCode) =>
        Names.TryGetValue(languageCode, out var name) ? name
        : Names.TryGetValue("en", out var en) ? en
        : Id;
}

/// <summary>One surah's metadata (Assets/surahs.json, bundled).</summary>
public sealed class SurahInfo
{
    public int Number { get; set; }
    public string NameArabic { get; set; } = "";
    public string NameTransliteration { get; set; } = "";
    public string NameEnglish { get; set; } = "";
    public int Ayahs { get; set; }
}

/// <summary>
/// One announcement banner from catalog/catalog.json ("announcements").
/// Catalog-driven like sounds: adding one on GitHub shows it in the app
/// (checked regularly), deleting it removes it — no app update. Shown as a
/// large banner carousel at the top of Home; closing one dismisses it for
/// good (the id is remembered in settings).
/// </summary>
public sealed class Announcement
{
    public string Id { get; set; } = "";
    public Dictionary<string, string> Titles { get; set; } = new();
    public Dictionary<string, string> Bodies { get; set; } = new();
    /// <summary>Optional banner image (absolute https URL or catalog-relative path).</summary>
    public string? Image { get; set; }
    /// <summary>Optional button label by language code.</summary>
    public Dictionary<string, string> ButtonLabels { get; set; } = new();
    /// <summary>Optional button link (https).</summary>
    public string? Link { get; set; }
    /// <summary>Show from this instant (null = immediately).</summary>
    public DateTimeOffset? StartsAt { get; set; }
    /// <summary>Hide after this instant (null = until removed from the catalog).</summary>
    public DateTimeOffset? EndsAt { get; set; }
    /// <summary>"banner" (Home carousel) or "notification" (Windows toast, once).</summary>
    public string Type { get; set; } = "banner";
    /// <summary>Country codes to show in (empty = everywhere).</summary>
    public List<string> Countries { get; set; } = new();
    /// <summary>City names to show in (empty = every city; case-insensitive).</summary>
    public List<string> Cities { get; set; } = new();
    /// <summary>Language codes to show in (empty = every language).</summary>
    public List<string> Languages { get; set; } = new();
    public int Order { get; set; }

    public string TitleFor(string languageCode) => Pick(Titles, languageCode);
    public string BodyFor(string languageCode) => Pick(Bodies, languageCode);
    public string ButtonLabelFor(string languageCode) => Pick(ButtonLabels, languageCode);

    private static string Pick(Dictionary<string, string> values, string languageCode) =>
        values.TryGetValue(languageCode, out var value) ? value
        : values.TryGetValue("en", out var en) ? en
        : values.Values.FirstOrDefault() ?? "";

    public bool IsActiveAt(DateTimeOffset now) =>
        (StartsAt is null || now >= StartsAt) && (EndsAt is null || now <= EndsAt);
}

/// <summary>Country/city/language targeting shared by banners and player content.</summary>
public static class Targeting
{
    public static bool Matches(List<string> countries, List<string> cities,
        List<string> languages, string? countryCode, string? cityName, string languageCode) =>
        (countries.Count == 0 || (countryCode is not null &&
            countries.Contains(countryCode, StringComparer.OrdinalIgnoreCase))) &&
        (cities.Count == 0 || (cityName is not null &&
            cities.Contains(cityName, StringComparer.OrdinalIgnoreCase))) &&
        (languages.Count == 0 ||
            languages.Contains(languageCode, StringComparer.OrdinalIgnoreCase));
}
