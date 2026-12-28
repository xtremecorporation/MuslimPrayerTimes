using System.Text.Json;
using PrayerTimes.App.Models;

namespace PrayerTimes.App.Services;

/// <summary>
/// Loads the offline country/city/flag data produced by another agent/coordinator.
///
/// REAL DATA FORMAT (coordinator-produced, also documented on the model classes):
///   countries.json — 250 countries: { code, name, capital, flag: "flags/bd.svg",
///     languages: [{code, name}], method, madhab, timezone }
///   cities.json    — 34,340 cities: { name, country, lat, lon, timezone, population, district? }
///   flags/&lt;code&gt;.svg — real SVG flag images (Windows does not render flag emoji);
///     the UI shows them with SvgImageSource.
///
/// Search order (first hit wins, so a catalog update in the user folder overrides the
/// bundled copy without an app update):
///   1. %LocalAppData%\PrayerTimes\Data\     (downloaded catalog updates)
///   2. &lt;app&gt;\Data\                     (linked from repo data/ at build time)
///   3. &lt;app&gt;\Assets\Data\              (bundled fallback)
/// Missing/corrupt data never crashes the app: the wizard then offers manual coordinates.
/// </summary>
public sealed class DataLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly SettingsService _settings;
    private List<Country>? _countries;
    private List<City>? _cities;

    public DataLoader(SettingsService settings) => _settings = settings;

    public bool HasData => Countries.Count > 0;

    public IReadOnlyList<Country> Countries => _countries ??= LoadCountries();
    public IReadOnlyList<City> Cities => _cities ??= LoadCities();

    public Country? CountryByCode(string? code) =>
        code is null ? null
        : Countries.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<City> CitiesOf(string countryCode) =>
        Cities.Where(c => string.Equals(c.Country, countryCode, StringComparison.OrdinalIgnoreCase))
              .OrderByDescending(c => c.Population).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
              .ToList();

    /// <summary>Nearest known city to a coordinate pair (for auto-detect labelling).</summary>
    public City? NearestCity(double latitude, double longitude)
    {
        City? best = null;
        var bestDistance = double.MaxValue;
        foreach (var city in Cities)
        {
            var dLat = city.Lat - latitude;
            var dLon = (city.Lon - longitude) * Math.Cos(latitude * Math.PI / 180.0);
            var distance = dLat * dLat + dLon * dLon;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = city;
            }
        }
        return best;
    }

    private IEnumerable<string> DataDirectories()
    {
        yield return Path.Combine(_settings.UserDataDirectory, "Data");
        yield return Path.Combine(AppContext.BaseDirectory, "Data");
        yield return Path.Combine(AppContext.BaseDirectory, "Assets", "Data");
    }

    private string? FindFile(string fileName)
    {
        foreach (var directory in DataDirectories())
        {
            var path = Path.Combine(directory, fileName);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private List<Country> LoadCountries()
    {
        var path = FindFile("countries.json");
        if (path is null) return new List<Country>();
        try
        {
            var json = File.ReadAllText(path);
            var countries = DeserializeArray<Country>(json, "countries");
            var dataDirectory = Path.GetDirectoryName(path)!;
            foreach (var country in countries)
            {
                country.FlagPath = ResolveFlagPath(country, dataDirectory);
                country.Languages ??= new List<CountryLanguage>();
            }
            return countries
                .Where(c => !string.IsNullOrWhiteSpace(c.Code) && !string.IsNullOrWhiteSpace(c.Name))
                .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        catch
        {
            return new List<Country>();
        }
    }

    private string? ResolveFlagPath(Country country, string dataDirectory)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(country.Flag))
            candidates.Add(Path.Combine(dataDirectory, country.Flag.Replace('/', Path.DirectorySeparatorChar)));
        // Conventional fallbacks if the "flag" field is absent.
        candidates.Add(Path.Combine(dataDirectory, "flags", country.Code.ToLowerInvariant() + ".svg"));
        candidates.Add(Path.Combine(dataDirectory, "flags", country.Code.ToLowerInvariant() + ".png"));
        return candidates.FirstOrDefault(File.Exists);
    }

    private List<City> LoadCities()
    {
        var path = FindFile("cities.json");
        if (path is null) return new List<City>();
        try
        {
            var json = File.ReadAllText(path);
            return DeserializeArray<City>(json, "cities")
                .Where(c => !string.IsNullOrWhiteSpace(c.Name) && !string.IsNullOrWhiteSpace(c.Country))
                .ToList();
        }
        catch
        {
            return new List<City>();
        }
    }

    /// <summary>Accepts both a bare JSON array and a { "&lt;wrapperKey&gt;": [...] } object.</summary>
    private static List<T> DeserializeArray<T>(string json, string wrapperKey)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(wrapperKey, out var wrapped) &&
            wrapped.ValueKind == JsonValueKind.Array)
        {
            return wrapped.Deserialize<List<T>>(JsonOptions) ?? new List<T>();
        }
        if (root.ValueKind == JsonValueKind.Array)
            return root.Deserialize<List<T>>(JsonOptions) ?? new List<T>();
        return new List<T>();
    }
}
