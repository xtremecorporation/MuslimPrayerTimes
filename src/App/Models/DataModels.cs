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
}

/// <summary>A sound the user can pick in settings: bundled, catalog, custom or silent.</summary>
public sealed record SoundOption(
    SoundSource Source,
    string? Id,
    string DisplayName,
    string Category,
    bool IsDownloaded,
    CatalogSound? CatalogEntry);
