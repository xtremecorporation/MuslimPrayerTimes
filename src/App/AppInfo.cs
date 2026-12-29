using System.Reflection;

namespace PrayerTimes.App;

/// <summary>
/// SINGLE SOURCE OF TRUTH for product identity (name, tagline, website, GitHub, update feed).
///
/// Product name given by Rayhan on 2026-12-29: "Muslim Prayer Times", with his supplied
/// logo in Assets\AppIcon.png / AppIcon.ico. Every window, the tray tooltip, the About
/// panel, notifications and the update feed read identity from here.
///
/// NOTE: <see cref="PackId"/> and the exe name (PrayerTimes.App.exe) must stay stable once
/// the first release ships, otherwise Velopack updates and the Inno uninstaller break.
/// </summary>
public static class AppInfo
{
    /// <summary>Product display name (Rayhan, 2026-12-29).</summary>
    public const string AppName = "Muslim Prayer Times";

    /// <summary>Short tagline shown in the About panel and setup wizard.</summary>
    public const string Tagline = "Prayer times in your system tray — accurate, offline, adhan included.";

    public const string CompanyName = "X-TREME CORPORATION";
    public const string MadeWithLine = "Made with ❤️ in Bangladesh";

    /// <summary>Product page on the X-TREME website (placeholder path until the page exists).</summary>
    public const string WebsiteUrl = "https://xtcorp.pro.bd";

    /// <summary>GitHub repository (placeholder until Rayhan creates/names the repo).</summary>
    public const string GitHubUrl = "https://github.com/xtremecorporation/MuslimPrayerTimes";

    /// <summary>
    /// Thank-you page opened in the browser after uninstall (installer mirrors
    /// this constant). The page lives on the X-TREME website at this reserved
    /// address. See docs/uninstall.md.
    /// </summary>
    public const string UninstallThankYouUrl =
        "https://xtcorp.pro.bd/muslim-prayer-times/thank-you";

    /// <summary>
    /// Control panel address — RESERVED for the X-TREME master panel
    /// (Rayhan, 2026-12-29): every product's control will live in one panel,
    /// and this app will point at that address once it is deployed. While
    /// empty the app reads the catalog from GitHub and sends no telemetry;
    /// once set, panel changes sync directly (ETag poll, no cache) and
    /// anonymous usage numbers go to the panel. See panel/README.md.
    /// </summary>
    public const string PanelBaseUrl = "";

    /// <summary>Velopack package id. Stable forever once released.</summary>
    public const string PackId = "PrayerTimes";

    /// <summary>Main exe file name inside the Velopack "current" folder.</summary>
    public const string MainExeName = "PrayerTimes.App.exe";

    /// <summary>
    /// Velopack update feed: the GitHub Releases "latest download" folder, addressed directly.
    /// Velopack's SimpleWebSource reads releases.win.json from this URL and downloads the
    /// .nupkg assets next to it — plain HTTPS file downloads, NO GitHub API, so there is no
    /// API rate limit (lesson learned from X-TREME PLAY'S).
    /// </summary>
    public const string UpdateFeedUrl = GitHubUrl + "/releases/latest/download";

    /// <summary>
    /// Remote sound/language/city catalog (content updates without an app update).
    /// ASSUMED location: catalog/catalog.json in the repo, served via raw.githubusercontent.com.
    /// The coordinator may move this; it is read only from here.
    /// </summary>
    public const string SoundCatalogUrl =
        "https://raw.githubusercontent.com/xtremecorporation/MuslimPrayerTimes/main/catalog/catalog.json";

    /// <summary>Registry value name used for auto-start (HKCU\...\Run).</summary>
    public const string AutoStartValueName = "PrayerTimes";

    /// <summary>Folder name under %LocalAppData% for settings, downloaded sounds, caches.</summary>
    public const string UserDataFolderName = "PrayerTimes";

    /// <summary>Version string for the About panel, e.g. "1.0.0".</summary>
    public static string Version
    {
        get
        {
            var info = typeof(AppInfo).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
            {
                // Strip any "+<git hash>" suffix SourceLink may add.
                var plus = info.IndexOf('+');
                return plus > 0 ? info[..plus] : info;
            }
            return typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        }
    }

    /// <summary>Build number for the About panel (4th version component).</summary>
    public static string BuildNumber =>
        typeof(AppInfo).Assembly.GetName().Version?.Revision.ToString() ?? "0";

    /// <summary>Full "Version 1.0.0 (build 0)" line.</summary>
    public static string VersionLine => $"Version {Version} (build {BuildNumber})";
}
